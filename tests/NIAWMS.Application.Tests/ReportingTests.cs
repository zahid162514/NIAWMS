using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Reporting;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;
public sealed class ReportingTests
{
    private readonly SyntheticWorkspace d=new();private readonly FixedActor actor=new("Employee");private readonly ReportClock clock=new();
    private IReportingQueries App=>new ReportingQueries(d,actor,d,clock);
    private AssetCustody Issued(string role,Guid? asset=null)
    {
        var employee=d.Employees.Single(e=>e.Id==FixedActor.ForRole(role).EmployeeId);var r=new EquipmentRequest(employee.Id,asset??d.Assets.Keys.First(),"Synthetic report fixture",clock.UtcNow.AddDays(-2),clock.UtcNow.AddHours(1),clock.UtcNow.AddDays(-3));
        r.Submit(employee.DepartmentId,clock.UtcNow.AddDays(-3));r.Decide(true,clock.UtcNow.AddDays(-3));d.Add(r);
        var checkout=new Checkout(r,FixedActor.ForRole("WarehouseOperator").UserId,AssetCondition.Good,clock.UtcNow.AddDays(-1));d.Add(checkout);r.Issue(clock.UtcNow.AddDays(-1));var c=new AssetCustody(checkout);d.Add(c);return c;
    }
    [Fact]public async Task OverdueIsStrictAndReturnedCustodyDisappearsImmediately()
    {
        var c=Issued("Employee");clock.UtcNow=clock.UtcNow.AddHours(1);
        Assert.Equal(0,(await App.ReadAsync(new(ReportKind.Assignments,ReportView.Overdue))).Data.Total);
        clock.UtcNow=clock.UtcNow.AddTicks(1);Assert.Equal(1,(await App.ReadAsync(new(ReportKind.Assignments,ReportView.Overdue))).Data.Total);
        c.Close(c.RowVersion,clock.UtcNow);Assert.Equal(0,(await App.ReadAsync(new(ReportKind.Assignments,ReportView.Overdue))).Data.Total);
    }
    [Fact]public async Task DepartmentIsFrozenAtIssueEvenAfterEmployeeMoves()
    {
        var c=Issued("Employee");var employee=d.Employees.Single(e=>e.Id==c.EmployeeId);employee.DepartmentId=SyntheticPeople.Departments.Single(x=>x.Code=="IT").Id;
        actor.Actor=FixedActor.ForRole("DepartmentManager");Assert.Equal(1,(await App.ReadAsync(new(ReportKind.Assignments,ReportView.Open))).Data.Total);
        actor.Actor=FixedActor.ForRole("Auditor") with{Permissions=NIAWMS.Application.Catalog.CatalogPermissions.ForRoles(["DepartmentManager"])};
        // Current actor still has an active IT employee; grant department scope without read-all.
        var p=actor.Actor.Permissions.ToHashSet();p.Add(NIAWMS.Application.Custody.CustodyPermissions.Department);actor.Actor=actor.Actor with{Permissions=p};
        Assert.Empty((await App.ReadAsync(new(ReportKind.Assignments,ReportView.Open))).Data.Rows);
        actor.Actor=FixedActor.ForRole("Employee");Assert.Single((await App.ReadAsync(new(ReportKind.Assignments,ReportView.Open))).Data.Rows);
    }
    [Fact]public async Task PrivateDraftsAndOtherDepartmentTotalsCannotLeakThroughSearchOrPaging()
    {
        foreach(var role in new[]{"Employee","WarehouseOperator","Auditor"})
        {
            var e=d.Employees.Single(e=>e.Id==FixedActor.ForRole(role).EmployeeId);var r=new EquipmentRequest(e.Id,d.Assets.Keys.First(),"Private",clock.UtcNow,clock.UtcNow.AddDays(1),clock.UtcNow);d.Add(r);
            if(role=="Auditor")r.Submit(e.DepartmentId,clock.UtcNow);
        }
        Assert.Single((await App.ReadAsync(new(ReportKind.Requests))).Data.Rows);
        actor.Actor=FixedActor.ForRole("DepartmentManager");Assert.Equal(0,(await App.ReadAsync(new(ReportKind.Requests,Term:"CAM",Page:9000))).Data.Total);
        actor.Actor=FixedActor.ForRole("WarehouseManager");Assert.Single((await App.ReadAsync(new(ReportKind.Requests))).Data.Rows);
    }
    [Fact]public async Task EveryDashboardCardMatchesItsDrilldownAndServiceDoesNotEraseCustody()
    {
        var c=Issued("Employee");d.Assets[c.AssetId].HoldForFault(clock.UtcNow);clock.UtcNow=clock.UtcNow.AddDays(1);
        var dashboard=await App.DashboardAsync();Assert.Equal(4,dashboard.Cards.Count);Assert.Null(dashboard.StockPairs);
        foreach(var card in dashboard.Cards)Assert.Equal(card.Count,(await App.ReadAsync(new(card.Kind,card.View))).Data.Total);
        Assert.Equal(1,dashboard.Cards.Single(c=>c.View==ReportView.Overdue).Count);Assert.Equal(1,(await App.ReadAsync(new(ReportKind.Assets,ReportView.Service))).Data.Total);
        Assert.Equal(1,dashboard.Cards.Single(c=>c.View==ReportView.Available).Count);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("WarehouseOperator")]
    public async Task RestrictedAuditAndReconciliationAreNotGrantedByBusinessAccess(string role)
    {actor.Actor=FixedActor.ForRole(role);await Assert.ThrowsAsync<RuleException>(()=>App.ReadAsync(new(ReportKind.Audit)));await Assert.ThrowsAsync<RuleException>(()=>App.ReconcileAsync());}
    [Fact]public async Task AdminAloneSeesSecurityAuditOnlyAndAuditorSeesOperationalOnly()
    {
        d.Stage(Guid.NewGuid(),"AccessChanged","Account",Guid.NewGuid());d.Stage(Guid.NewGuid(),"AssetRegistered","Asset",d.Assets.Keys.First());clock.UtcNow=DateTimeOffset.UtcNow;
        actor.Actor=FixedActor.ForRole(Roles.Administrator);var admin=await App.ReadAsync(new(ReportKind.Audit));Assert.Single(admin.Data.Rows);Assert.Equal("AccessChanged",admin.Data.Rows[0].Title);await Assert.ThrowsAsync<RuleException>(()=>App.DashboardAsync());
        actor.Actor=FixedActor.ForRole("Auditor");var audit=await App.ReadAsync(new(ReportKind.Audit));Assert.Single(audit.Data.Rows);Assert.Equal("AssetRegistered",audit.Data.Rows[0].Title);
    }
    [Fact]public async Task ReadOnlyReconciliationFindsOrphanLedgerPairs()
    {
        actor.Actor=FixedActor.ForRole("Auditor");Assert.True((await App.ReconcileAsync()).IsClean);
        var item=d.Items.Values.Single(i=>i.Code=="HDMI");var bin=d.Locations.Values.First();var balance=new Domain.Inventory.StockBalance(item.Id,bin.Id);balance.ApplyDelta(4,"EA",clock.UtcNow);d.Add(balance);
        Assert.Equal(1,(await App.ReconcileAsync()).BalanceMismatches);Assert.Empty(d.Audit);
    }
    [Fact]public void DatesPaginationAndSortAreBoundedAndDhakaUsesHalfOpenUtcInterval()
    {
        var q=ReportingQueries.Normalize(new(ReportKind.Movements,From:new(2026,11,1),To:new(2026,11,2),Page:-1,PageSize:1000),clock.UtcNow);
        Assert.Equal(new DateTimeOffset(2026,10,31,18,0,0,TimeSpan.Zero),q.FromUtc.ToUniversalTime());Assert.Equal(TimeSpan.FromDays(1),q.ToUtc-q.FromUtc);Assert.Equal(1,q.Search.Page);Assert.Equal(100,q.Search.PageSize);
        Assert.Throws<RuleException>(()=>ReportingQueries.Normalize(new(Sort:"SQL expression"),clock.UtcNow));
        Assert.Throws<RuleException>(()=>ReportingQueries.Normalize(new(ReportKind.Assets,ReportView.Overdue),clock.UtcNow));
        Assert.Throws<RuleException>(()=>ReportingQueries.Normalize(new(From:new(2020,1,1),To:new(2026,1,1)),clock.UtcNow));
    }
    [Fact]public async Task CustodyReadAllDoesNotGrantRequestReadAllAndUnverifiedPrivilegedActorIsDenied()
    {
        var employee=d.Employees.Single(e=>e.Id==FixedActor.ForRole("Employee").EmployeeId);var request=new EquipmentRequest(employee.Id,d.Assets.Keys.First(),"Synthetic private scope",clock.UtcNow,clock.UtcNow.AddDays(1),clock.UtcNow);request.Submit(employee.DepartmentId,clock.UtcNow);d.Add(request);
        actor.Actor=FixedActor.ForRole("WarehouseOperator");var p=actor.Actor.Permissions.ToHashSet();p.Remove(NIAWMS.Application.Requests.RequestPermissions.All);actor.Actor=actor.Actor with{Permissions=p};
        Assert.Empty((await App.ReadAsync(new(ReportKind.Requests))).Data.Rows);
        actor.Actor=actor.Actor with{MfaSatisfied=false};Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.DashboardAsync())).Code);
    }
    [Fact]public async Task PendingDecisionsExcludeSelfAndOtherDepartments()
    {
        foreach(var role in new[]{"Employee","DepartmentManager","Auditor"}){var e=d.Employees.Single(e=>e.Id==FixedActor.ForRole(role).EmployeeId);var r=new EquipmentRequest(e.Id,d.Assets.Keys.First(),"Synthetic review",clock.UtcNow,clock.UtcNow.AddDays(1),clock.UtcNow);r.Submit(e.DepartmentId,clock.UtcNow);d.Add(r);}
        actor.Actor=FixedActor.ForRole("DepartmentManager");Assert.Equal(1,(await App.ReadAsync(new(ReportKind.Requests,ReportView.Pending))).Data.Total);
        Assert.Equal(1,(await App.DashboardAsync()).Cards.Single(c=>c.View==ReportView.Pending).Count);
        actor.Actor=FixedActor.ForRole("WarehouseOperator");await Assert.ThrowsAsync<RuleException>(()=>App.ReadAsync(new(ReportKind.Requests,ReportView.Pending)));
    }
}
public sealed class ReportClock:IClock{public DateTimeOffset UtcNow {get;set;}=new(2026,11,16,12,0,0,TimeSpan.Zero);}
