using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Catalog;
namespace NIAWMS.TestSupport;
public sealed partial class SyntheticWorkspace:IMaintenanceStore
{
    private IEnumerable<MaintenanceTicket> ScopedFaults(MaintenanceScope s)=>Tickets.Values.Where(t=>s.All||t.ReporterUserId==s.UserId||Custodies.Values.Any(c=>
        (c.Id==t.ReportedCustodyId||Returns.Values.Any(r=>r.Id==t.SourceReturnId&&r.CustodyId==c.Id))&&(c.EmployeeId==s.EmployeeId||(s.Department&&c.DepartmentIdAtIssue==s.DepartmentId))));
    public Task<bool> CanReadAssetAsync(Guid assetId,MaintenanceScope s)=>Task.FromResult(s.All||ScopedFaults(s).Any(t=>t.AssetId==assetId)||Custodies.Values.Any(c=>c.AssetId==assetId&&c.ClosedAtUtc==null&&(c.EmployeeId==s.EmployeeId||(s.Department&&c.DepartmentIdAtIssue==s.DepartmentId))));
    public Task<MaintenanceTicket?> FindAsync(Guid id,MaintenanceScope scope,bool forUpdate=false)=>Task.FromResult(ScopedFaults(scope).SingleOrDefault(t=>t.Id==id));
    public Task<Page<FaultRow>> ListAsync(FaultSearch search,MaintenanceScope scope)
    {
        var q=ScopedFaults(scope).Where(t=>(search.IncludeClosed||t.State!=TicketState.Closed)&&(search.AssetId==null||t.AssetId==search.AssetId)).OrderByDescending(t=>t.ReportedAtUtc).ThenByDescending(t=>t.Id)
            .Select(t=>new FaultRow(t.Id,t.AssetId,Assets[t.AssetId].AssetTag,t.Description,t.State,t.ReportedAtUtc,Assets[t.AssetId].ServiceStatus)).ToArray();
        return Task.FromResult(new Page<FaultRow>(q.Skip((search.Page-1)*25).Take(25).ToArray(),q.Length,search.Page));
    }
    public Task<IReadOnlyList<ServiceAction>> ActionsAsync(Guid? ticketId,Guid? assetId)=>Task.FromResult<IReadOnlyList<ServiceAction>>(ServiceActions.Values.Where(a=>ticketId!=null?a.TicketId==ticketId:a.AssetId==assetId&&a.TicketId==null).OrderByDescending(a=>a.AtUtc).ThenByDescending(a=>a.Id).Take(50).ToArray());
    public Task<int> OpenCountAsync(Guid assetId,MaintenanceScope scope)=>Task.FromResult(ScopedFaults(scope).Count(t=>t.AssetId==assetId&&t.State!=TicketState.Closed));
    public void ExpectVersion(MaintenanceTicket ticket,byte[] version){CatalogRules.RequireVersion(ticket.RowVersion,version);ticket.RowVersion=Next();}
}
