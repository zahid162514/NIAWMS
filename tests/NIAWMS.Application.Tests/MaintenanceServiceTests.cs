using NIAWMS.Application.Custody;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;
public sealed class MaintenanceServiceTests
{
    private readonly SyntheticWorkspace d=new();private readonly FixedActor actor=new("WarehouseOperator");private readonly CustodyClock clock=new();
    private IMaintenanceService App=>new MaintenanceService(d,d,d,d,d,d,actor,d,clock);
    private ICustodyService Equipment=>new CustodyService(d,d,d,d,new ReturnFaultOperations(d,d,clock),d,actor,d,clock);
    private Guid AssetId=>d.Assets.Keys.First();
    private void Role(string role)=>actor.Actor=FixedActor.ForRole(role);
    private ReportFaultCommand Report(Guid? asset=null)=>new(asset??AssetId,"Synthetic camera defect",d.Assets[asset??AssetId].RowVersion.ToArray(),Guid.NewGuid());
    private FaultWorkCommand Work(Guid id,InspectionOutcome? outcome=null)=>new(id,"Synthetic service evidence",outcome,d.Tickets[id].RowVersion.ToArray(),d.Assets[d.Tickets[id].AssetId].RowVersion.ToArray(),Guid.NewGuid());
    private AssetServiceCommand Decision()=>new(AssetId,"Synthetic manager decision",d.Assets[AssetId].RowVersion.ToArray(),Guid.NewGuid(),InspectionOutcome.Passed,AssetCondition.Good);
    private async Task<Guid> Issue(string owner="Employee")
    {
        Role("WarehouseOperator");var e=d.Employees.Single(e=>e.Id==FixedActor.ForRole(owner).EmployeeId);var r=new EquipmentRequest(e.Id,AssetId,"Synthetic approved use",clock.UtcNow.AddHours(-1),clock.UtcNow.AddDays(1),clock.UtcNow);r.Submit(e.DepartmentId,clock.UtcNow);r.Decide(true,clock.UtcNow);d.Add(r);
        return (await Equipment.CheckoutAsync(new(r.Id,AssetId,AssetCondition.Good,r.RowVersion.ToArray(),d.Assets[AssetId].RowVersion.ToArray(),Guid.NewGuid()))).Id;
    }
    private async Task Return(Guid id)
    {Role("WarehouseOperator");var s=await Equipment.DetailsAsync(id);await Equipment.ReturnAsync(new(id,s.Custody.AssetId,d.Locations.Keys.First(),AssetCondition.Good,"",InspectionOutcome.Passed,"Synthetic physical return",true,s.Custody.RowVersion.ToArray(),s.AssetVersion.ToArray(),s.RequestVersion.ToArray(),Guid.NewGuid()));}
    [Fact]public async Task FaultWhileIssuedPreservesCustodyAndOnlySeparateManagerClearanceRestoresService()
    {
        var custody=await Issue();Role("Employee");var cmd=Report();var result=await App.ReportAsync(cmd);Assert.Equal(result,await App.ReportAsync(cmd));Assert.Null(d.Custodies[custody].ClosedAtUtc);Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[AssetId].ServiceStatus);
        Role("WarehouseOperator");await App.NoteAsync(Work(result.Id));await App.InspectAsync(Work(result.Id,InspectionOutcome.Passed));Role("WarehouseManager");await App.CloseAsync(Work(result.Id));Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[AssetId].ServiceStatus);
        Assert.Equal("AssetNotReadyForService",(await Assert.ThrowsAsync<RuleException>(()=>App.ClearAsync(Decision()))).Code);
        await Return(custody);Role("WarehouseManager");var clear=Decision();await App.ClearAsync(clear);await App.ClearAsync(clear);Assert.Equal(ServiceStatus.InService,d.Assets[AssetId].ServiceStatus);Assert.Single(d.ServiceActions.Values,a=>a.Kind==ServiceActionKind.Cleared);Assert.NotNull(d.Custodies[custody].ClosedAtUtc);
    }
    [Fact]public async Task TwoFaultsFailedInspectionAndNewWorkPreventPrematureClearance()
    {
        var one=await App.ReportAsync(Report());var two=await App.ReportAsync(Report());await App.InspectAsync(Work(one.Id,InspectionOutcome.Failed));Role("WarehouseManager");await Assert.ThrowsAsync<RuleException>(()=>App.CloseAsync(Work(one.Id)));
        await App.InspectAsync(Work(one.Id,InspectionOutcome.Passed));await App.NoteAsync(Work(one.Id));await Assert.ThrowsAsync<RuleException>(()=>App.CloseAsync(Work(one.Id)));
        await App.InspectAsync(Work(one.Id,InspectionOutcome.Passed));await App.CloseAsync(Work(one.Id));await Assert.ThrowsAsync<RuleException>(()=>App.ClearAsync(Decision()));Assert.Equal(TicketState.Open,d.Tickets[two.Id].State);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("Auditor")][InlineData("SystemAdministrator")][InlineData("WarehouseOperator")]
    public async Task OnlyWarehouseManagerClosesClearsAndChangesExceptionalState(string role)
    {
        var t=await App.ReportAsync(Report());await App.InspectAsync(Work(t.Id,InspectionOutcome.Passed));Role(role);
        foreach(var action in new Func<Task<NIAWMS.Application.Common.Transactions.OperationResult>>[]{()=>App.CloseAsync(Work(t.Id)),()=>App.ClearAsync(Decision()),()=>App.LostAsync(Decision()),()=>App.RetireAsync(Decision()),()=>App.UnavailableAsync(Decision())})
            Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(action)).Code);
        Assert.Equal(TicketState.InProgress,d.Tickets[t.Id].State);
    }
    [Fact]public async Task OwnAndDepartmentReportScopeDoesNotBecomeGlobalWhenAuditorRolesCombine()
    {
        await Issue("WarehouseManager");Role("Employee");await Assert.ThrowsAsync<RuleException>(()=>App.ReportAsync(Report()));
        var permissions=actor.Actor.Permissions.ToHashSet();permissions.UnionWith(MaintenancePermissions.ForRoles(["Auditor"]));actor.Actor=actor.Actor with{Permissions=permissions};Assert.False((await App.AssetAsync(AssetId)).CanReport);await Assert.ThrowsAsync<RuleException>(()=>App.ReportAsync(Report()));
        Role("DepartmentManager");Assert.True((await App.AssetAsync(AssetId)).CanReport);d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId).DepartmentId=SyntheticPeople.ItId;await Assert.ThrowsAsync<RuleException>(()=>App.ReportAsync(Report()));
    }
    [Fact]public async Task HistoricalCustodyDoesNotExposeAnotherPersonsLaterFaults()
    {
        var old=await Issue();Role("Employee");var own=await App.ReportAsync(Report());await Return(old);Role("WarehouseOperator");var later=await App.ReportAsync(Report());
        Role("Employee");Assert.Equal(own.Id,(await App.TicketAsync(own.Id)).Ticket.Id);Assert.Equal("NotFound",(await Assert.ThrowsAsync<RuleException>(()=>App.TicketAsync(later.Id))).Code);Assert.Single((await App.ListAsync(new())).Rows);
    }
    [Fact]public async Task FaultAndClearanceReplayMismatchAndFailuresDoNotDuplicateOrLeakPartialChanges()
    {
        var command=Report();d.FailFaultStaging=true;await Assert.ThrowsAsync<IOException>(()=>App.ReportAsync(command));Assert.Empty(d.Tickets);Assert.Empty(d.ServiceActions);Assert.Empty(d.Audit);Assert.Empty(d.Receipts);Assert.Equal(ServiceStatus.InService,d.Assets[AssetId].ServiceStatus);
        d.FailFaultStaging=false;var t=await App.ReportAsync(command);Assert.Equal(t,await App.ReportAsync(command));Assert.Equal("IdempotencyConflict",(await Assert.ThrowsAsync<RuleException>(()=>App.ReportAsync(command with{Description="Changed intent"}))).Code);
        var work=Work(t.Id,InspectionOutcome.Passed);d.FailBeforeCompletion=true;await Assert.ThrowsAsync<IOException>(()=>App.InspectAsync(work));Assert.Null(d.Tickets[t.Id].LastInspection);d.FailBeforeCompletion=false;await App.InspectAsync(work);Role("WarehouseManager");await App.CloseAsync(Work(t.Id));
        var clear=Decision();d.FailBeforeCompletion=true;await Assert.ThrowsAsync<IOException>(()=>App.ClearAsync(clear));Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[AssetId].ServiceStatus);d.FailBeforeCompletion=false;await App.ClearAsync(clear);
    }
    [Fact]public async Task ANewFaultInvalidatesOldClearanceAndTicketVersionsAreNotForced()
    {
        Role("WarehouseManager");await App.UnavailableAsync(Decision());var stale=Decision();Role("WarehouseOperator");var ticket=await App.ReportAsync(Report());Role("WarehouseManager");Assert.Equal("Conflict",(await Assert.ThrowsAsync<RuleException>(()=>App.ClearAsync(stale))).Code);
        var work=Work(ticket.Id,InspectionOutcome.Passed);await App.InspectAsync(work);await Assert.ThrowsAsync<RuleException>(()=>App.NoteAsync(work with{OperationKey=Guid.NewGuid()}));Assert.Equal(InspectionOutcome.Passed,d.Tickets[ticket.Id].LastInspection);
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task LostOrRetiredWhileIssuedKeepsCustodyAndSurvivesHealthyReturn(bool retired)
    {
        var id=await Issue();Role("WarehouseManager");if(retired)await App.RetireAsync(Decision());else await App.LostAsync(Decision());Assert.Null(d.Custodies[id].ClosedAtUtc);await Return(id);Role("WarehouseManager");await Assert.ThrowsAsync<RuleException>(()=>App.ClearAsync(Decision()));Assert.Equal(retired?ServiceStatus.Retired:ServiceStatus.Lost,d.Assets[AssetId].ServiceStatus);
    }
    [Fact]public async Task MissingMfaInactiveActorAndInvalidClearanceCannotChangeService()
    {
        Role("WarehouseManager");actor.Actor=actor.Actor with{MfaSatisfied=false};await Assert.ThrowsAsync<RuleException>(()=>App.LostAsync(Decision()));Role("WarehouseManager");await App.UnavailableAsync(Decision());await Assert.ThrowsAsync<RuleException>(()=>App.ClearAsync(Decision() with{Inspection=InspectionOutcome.Failed}));
        d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId).IsActive=false;await Assert.ThrowsAsync<RuleException>(()=>App.ClearAsync(Decision()));Assert.Equal(ServiceStatus.Unavailable,d.Assets[AssetId].ServiceStatus);
    }
}
