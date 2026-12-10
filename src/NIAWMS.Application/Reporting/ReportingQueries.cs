using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Reporting;

public sealed class ReportingQueries(IReportStore store,ICurrentActor current,NIAWMS.Application.Organization.IPeopleDirectory people,IClock clock):IReportingQueries
{
    private async Task<(ActorContext Actor,ReportScope Scope)> ScopeAsync(bool business)
    {
        var actor=await current.RequireAsync();
        var security=actor.Permissions.Contains("Accounts.Manage")&&actor.MfaSatisfied;
        if(!business&&security&&!actor.Permissions.Contains(CatalogPermissions.Read))return(actor,new(new(Guid.Empty,Guid.Empty,false,false),false,false,false,true));
        if(!actor.Permissions.Contains(CatalogPermissions.Read)||actor.EmployeeId is null)throw new RuleException("Forbidden");
        if(actor.Permissions.Contains(RequestPermissions.Mfa)&&!actor.MfaSatisfied)throw new RuleException("Forbidden");
        var person=await people.PersonAsync(actor.UserId)??throw new RuleException("ActiveEmployeeRequired");
        if(person.Id!=actor.EmployeeId)throw new RuleException("Forbidden");
        return(actor,new(new(person.Id,person.DepartmentId,actor.Permissions.Contains(CustodyPermissions.All),actor.Permissions.Contains(CustodyPermissions.Department)),
            actor.Permissions.Contains(StockPermissions.Read),actor.Permissions.Contains(CatalogPermissions.History),actor.Permissions.Contains(ReportPermissions.Audit),security,actor.Permissions.Contains(RequestPermissions.Decide)&&actor.MfaSatisfied,
            new(person.Id,person.DepartmentId,actor.Permissions.Contains(RequestPermissions.All),actor.Permissions.Contains(RequestPermissions.Department))));
    }
    public static ReportQuery Normalize(ReportSearch s,DateTimeOffset now)
    {
        if(!Enum.IsDefined(s.Kind)||!Enum.IsDefined(s.View)||s.Sort is not ("name" or "newest" or "oldest"))throw new RuleException("InvalidReportFilter");
        var allowed=s.Kind switch
        {
            ReportKind.Assets=>s.View is ReportView.All or ReportView.Available or ReportView.Service,
            ReportKind.Assignments=>s.View is ReportView.All or ReportView.Open or ReportView.Overdue,
            ReportKind.Requests=>s.View is ReportView.All or ReportView.Mine or ReportView.Submitted or ReportView.Approved or ReportView.Pending,
            ReportKind.Balances=>s.View is ReportView.All or ReportView.Zero,
            _=>s.View==ReportView.All
        };
        if(!allowed||s.Term?.Length>100)throw new RuleException("InvalidReportFilter");
        var today=DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(6)).DateTime);
        var from=s.From??today.AddDays(-29);var to=s.To??today.AddDays(1);
        if(to<=from||to.DayNumber-from.DayNumber>366||from.Year<2000||to.Year>2100)throw new RuleException("InvalidReportDates");
        if(s.Kind==ReportKind.AssetHistory&&(s.AssetId is null||s.AssetId==Guid.Empty))throw new RuleException("InvalidReportFilter");
        return new(s with{Page=Math.Clamp(s.Page,1,10000),PageSize=Math.Clamp(s.PageSize,1,100),Term=s.Term?.Trim(),From=from,To=to},now,
            new(from.ToDateTime(TimeOnly.MinValue),TimeSpan.FromHours(6)),new(to.ToDateTime(TimeOnly.MinValue),TimeSpan.FromHours(6)));
    }
    private static void Require(ReportKind kind,ReportScope scope)
    {
        if((kind is ReportKind.Balances or ReportKind.Movements)&&!scope.Stock
            ||kind==ReportKind.AssetHistory&&!scope.History
            ||kind==ReportKind.Audit&&!scope.OperationalAudit&&!scope.SecurityAudit)throw new RuleException("Forbidden");
    }
    public async Task<ReportPage> ReadAsync(ReportSearch search)
    {
        var(_,scope)=await ScopeAsync(search.Kind!=ReportKind.Audit);Require(search.Kind,scope);
        if(search.View==ReportView.Pending&&!scope.Reviewer)throw new RuleException("Forbidden");
        var q=Normalize(search,clock.UtcNow);return new(q,await store.ReadAsync(q,scope));
    }
    public async Task<Dashboard> DashboardAsync()
    {
        var(actor,scope)=await ScopeAsync(true);var now=clock.UtcNow;var cards=new List<ReportCard>();
        async Task Add(string title,ReportKind kind,ReportView view,string unit)=>cards.Add(new(title,await store.CountAsync(Normalize(new(kind,view),now),scope),kind,view,unit));
        var warehouse=actor.Permissions.Contains(CustodyPermissions.Operate);
        if(warehouse)await Add("Approved requests",ReportKind.Requests,ReportView.Approved,"requests");
        else if(scope.Reviewer)await Add("Department decisions",ReportKind.Requests,ReportView.Pending,"requests");
        else await Add("Available equipment",ReportKind.Assets,ReportView.Available,"assets");
        await Add(scope.Records.ReadAll?"Open custody":scope.Records.ReadDepartment?"Department / own custody":"Your open custody",ReportKind.Assignments,ReportView.Open,"assignments");
        await Add("Overdue custody",ReportKind.Assignments,ReportView.Overdue,"assignments");
        if(warehouse)await Add("Service attention",ReportKind.Assets,ReportView.Service,"assets");
        else if(scope.Records.ReadAll)await Add("Active assets",ReportKind.Assets,ReportView.All,"assets");
        else await Add("Your requests",ReportKind.Requests,ReportView.Mine,"requests");
        int? pairs=null,zero=null;if(scope.Stock){pairs=await store.CountAsync(Normalize(new(ReportKind.Balances),now),scope);zero=await store.CountAsync(Normalize(new(ReportKind.Balances,ReportView.Zero),now),scope);}
        return new(now,cards,pairs,zero,scope.OperationalAudit,scope.OperationalAudit);
    }
    public async Task<Reconciliation> ReconcileAsync()
    {
        var(_,scope)=await ScopeAsync(true);if(!scope.OperationalAudit)throw new RuleException("Forbidden");
        return await store.ReconcileAsync(clock.UtcNow);
    }
}
