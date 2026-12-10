using NIAWMS.Application.Common.Pagination;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Catalog;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Maintenance;
public sealed class MaintenanceStore(NiawmsDbContext db):IMaintenanceStore
{
    public static IQueryable<MaintenanceTicket> Scoped(NiawmsDbContext context,IQueryable<MaintenanceTicket> q,MaintenanceScope s)=>q.Where(t=>s.All||t.ReporterUserId==s.UserId||context.AssetCustodies.Any(c=>
        (c.Id==t.ReportedCustodyId||context.ReturnRecords.Any(r=>r.Id==t.SourceReturnId&&r.CustodyId==c.Id))&&(c.EmployeeId==s.EmployeeId||(s.Department&&c.DepartmentIdAtIssue==s.DepartmentId))));
    public async Task<bool> CanReadAssetAsync(Guid assetId,MaintenanceScope scope)=>scope.All
        ||await Scoped(db,db.MaintenanceTickets,scope).AnyAsync(t=>t.AssetId==assetId)
        ||await db.AssetCustodies.AnyAsync(c=>c.AssetId==assetId&&c.ClosedAtUtc==null&&(c.EmployeeId==scope.EmployeeId||(scope.Department&&c.DepartmentIdAtIssue==scope.DepartmentId)));
    public Task<MaintenanceTicket?> FindAsync(Guid id,MaintenanceScope scope,bool forUpdate=false)
    {
        if(forUpdate&&db.Database.CurrentTransaction is null)throw new InvalidOperationException("Maintenance guards require a transaction.");
        var q=forUpdate?db.MaintenanceTickets.FromSqlInterpolated($"SELECT * FROM [MaintenanceTickets] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id}"):db.MaintenanceTickets.AsNoTracking();
        return Scoped(db,q,scope).SingleOrDefaultAsync(t=>t.Id==id);
    }
    public static IQueryable<FaultRow> Rows(NiawmsDbContext context,FaultSearch s,MaintenanceScope scope)=>from t in Scoped(context,context.MaintenanceTickets.AsNoTracking(),scope)
        join a in context.Assets on t.AssetId equals a.Id where (s.IncludeClosed||t.State!=TicketState.Closed)&&(s.AssetId==null||t.AssetId==s.AssetId)
        select new FaultRow(t.Id,a.Id,a.AssetTag,t.Description,t.State,t.ReportedAtUtc,a.ServiceStatus){Id=t.Id,ReportedUtc=t.ReportedAtUtc};
    public async Task<Page<FaultRow>> ListAsync(FaultSearch search,MaintenanceScope scope)
    {
        var q=Rows(db,search,scope);return new(await q.OrderByDescending(t=>t.ReportedUtc).ThenByDescending(t=>t.Id).ReadPage(search.Page).ToArrayAsync(),await q.CountAsync(),search.Page);
    }
    public async Task<IReadOnlyList<ServiceAction>> ActionsAsync(Guid? ticketId,Guid? assetId)
    {
        if((ticketId is null)==(assetId is null))throw new InvalidOperationException("Exactly one history anchor is required.");
        return await db.ServiceActions.AsNoTracking().Where(a=>ticketId!=null?a.TicketId==ticketId:a.AssetId==assetId&&a.TicketId==null).OrderByDescending(a=>a.AtUtc).ThenByDescending(a=>a.Id).Take(50).ToArrayAsync();
    }
    public Task<int> OpenCountAsync(Guid assetId,MaintenanceScope scope)=>Scoped(db,db.MaintenanceTickets,scope).CountAsync(t=>t.AssetId==assetId&&t.State!=TicketState.Closed);
    public void ExpectVersion(MaintenanceTicket ticket,byte[] version)
    {CatalogRules.RequireVersion(ticket.RowVersion,version);db.Entry(ticket).Property(t=>t.RowVersion).OriginalValue=version;db.Entry(ticket).Property(t=>t.UpdatedAtUtc).IsModified=true;}
}
