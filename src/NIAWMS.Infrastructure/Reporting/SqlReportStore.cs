using NIAWMS.Application.Common.Pagination;
using NIAWMS.Infrastructure.Custody;
using NIAWMS.Infrastructure.Requests;
using System.Data;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Reporting;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;

using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Reporting;

public sealed class SqlReportStore(NiawmsDbContext db):IReportStore
{
    public static IQueryable<ReportRow> Rows(NiawmsDbContext d,ReportQuery q,ReportScope s)
    {
        var f=q.Search;
        IQueryable<ReportRow> rows;
        switch(f.Kind)
        {
            case ReportKind.Assets:
                var assets=from a in d.Assets.AsNoTracking() join i in d.CatalogItems on a.CatalogItemId equals i.Id
                    join c in d.Categories on i.CategoryId equals c.Id where a.IsActive
                    select new{a,i,c};
                if(f.View==ReportView.Available)assets=assets.Where(x=>x.i.IsActive&&x.c.IsActive&&x.i.TrackingType==TrackingType.Serialized
                    &&x.a.ServiceStatus==ServiceStatus.InService&&(x.a.Condition==AssetCondition.Good||x.a.Condition==AssetCondition.Fair)
                    &&!d.AssetCustodies.Any(c=>c.AssetId==x.a.Id&&c.ClosedAtUtc==null)&&!d.MaintenanceTickets.Any(t=>t.AssetId==x.a.Id&&t.State!=TicketState.Closed));
                if(f.View==ReportView.Service)assets=assets.Where(x=>x.a.ServiceStatus!=ServiceStatus.InService||d.MaintenanceTickets.Any(t=>t.AssetId==x.a.Id&&t.State!=TicketState.Closed));
                rows=assets.Select(x=>new ReportRow{Id=x.a.Id,TieId=x.a.Id,Title=x.a.AssetTag,Detail=x.i.Name,Status=x.a.ServiceStatus.ToString(),AtUtc=x.a.UpdatedAtUtc});break;
            case ReportKind.Assignments:
                var custody=CustodyStore.Scoped(d.AssetCustodies.AsNoTracking(),s.Records);
                if(f.View is ReportView.Open or ReportView.Overdue)custody=custody.Where(c=>c.ClosedAtUtc==null);
                rows=from c in custody join h in d.Checkouts on c.CheckoutId equals h.Id
                    join a in d.Assets on c.AssetId equals a.Id join e in d.Employees on c.EmployeeId equals e.Id
                    join dept in d.Departments on c.DepartmentIdAtIssue equals dept.Id
                    where f.View!=ReportView.Overdue||(c.ClosedAtUtc==null&&h.DueAtUtc<q.AsOfUtc)
                    select new ReportRow{Id=c.Id,TieId=c.Id,Title=a.AssetTag,Detail=e.DisplayName+" · "+dept.Name,Status=c.ClosedAtUtc==null?"Open":"Returned",AtUtc=h.DueAtUtc};break;
            case ReportKind.Requests:
                var requests=RequestStore.Scoped(d.EquipmentRequests.AsNoTracking(),s.Requests);
                if(f.View==ReportView.Mine)requests=requests.Where(r=>r.RequesterEmployeeId==s.Records.EmployeeId);
                if(f.View==ReportView.Submitted)requests=requests.Where(r=>r.State==RequestState.Submitted);
                if(f.View==ReportView.Approved)requests=requests.Where(r=>r.State==RequestState.Approved);
                if(f.View==ReportView.Pending)requests=requests.Where(r=>s.Reviewer&&r.State==RequestState.Submitted&&r.DepartmentIdAtSubmission==s.Records.DepartmentId&&r.RequesterEmployeeId!=s.Records.EmployeeId);
                rows=from r in requests join a in d.Assets on r.AssetId equals a.Id join e in d.Employees on r.RequesterEmployeeId equals e.Id
                    select new ReportRow{Id=r.Id,TieId=r.Id,Title=a.AssetTag,Detail=e.DisplayName,Status=r.State.ToString(),AtUtc=r.CreatedAtUtc};break;
            case ReportKind.Balances:
                rows=from b in d.StockBalances.AsNoTracking() join i in d.CatalogItems on b.CatalogItemId equals i.Id
                    join l in d.StorageLocations on b.StorageLocationId equals l.Id join w in d.Warehouses on l.WarehouseId equals w.Id
                    where f.View!=ReportView.Zero||b.Quantity==0&&i.IsActive&&l.IsActive&&w.IsActive&&i.TrackingType==TrackingType.Quantity&&d.Categories.Any(c=>c.Id==i.CategoryId&&c.IsActive)
                    select new ReportRow{Id=b.Id,TieId=b.Id,Title=i.Code+" · "+i.Name,Detail=w.Code+" / "+l.Code,Status="On hand",Quantity=b.Quantity,Unit=i.UnitCode,AtUtc=b.UpdatedAtUtc};break;
            case ReportKind.Movements:
                rows=from l in d.StockMovementLines.AsNoTracking() join m in d.StockMovements on l.MovementId equals m.Id
                    join i in d.CatalogItems on l.CatalogItemId equals i.Id join b in d.StorageLocations on l.StorageLocationId equals b.Id
                    where m.PostedAtUtc>=q.FromUtc&&m.PostedAtUtc<q.ToUtc
                    select new ReportRow{Id=m.Id,TieId=l.Id,Title=i.Code+" · "+b.Code,Detail=m.Reference,Status=m.Type.ToString(),Quantity=l.SignedQuantity,Unit=l.UnitCode,AtUtc=m.PostedAtUtc};break;
            default:
                var audit=d.AuditEvents.AsNoTracking().Where(a=>a.AtUtc>=q.FromUtc&&a.AtUtc<q.ToUtc);
                if(f.Kind==ReportKind.AssetHistory)audit=audit.Where(a=>a.EntityType=="Asset"&&a.EntityId==f.AssetId);
                else if(!s.OperationalAudit)audit=audit.Where(a=>a.EntityType=="Account"||a.EntityType=="Department"||a.EntityType=="Employee"||a.EntityType=="Security");
                else audit=audit.Where(a=>a.EntityType!="Account"&&a.EntityType!="Security"&&a.EntityType!="Employee"&&a.EntityType!="Department");
                rows=audit.Select(a=>new ReportRow{Id=a.Id,TieId=a.Id,Title=a.Action,Detail=a.EntityType+" · "+a.EntityId.ToString()+" · actor "+a.ActorId.ToString()+" · "+(a.Reason??""),Status=a.Outcome,AtUtc=a.AtUtc,ActorId=a.ActorId,RecordId=a.EntityId,RecordType=a.EntityType,Reason=a.Reason});break;
        }
        if(!string.IsNullOrEmpty(f.Term))rows=rows.Where(r=>r.Title.Contains(f.Term)||r.Detail.Contains(f.Term));
        return rows;
    }
    public static IOrderedQueryable<ReportRow> Ordered(IQueryable<ReportRow> rows,string sort)=>sort switch
    {
        "newest"=>rows.OrderByDescending(r=>r.AtUtc).ThenBy(r=>r.Id).ThenBy(r=>r.TieId),
        "oldest"=>rows.OrderBy(r=>r.AtUtc).ThenBy(r=>r.Id).ThenBy(r=>r.TieId),
        _=>rows.OrderBy(r=>r.Title).ThenBy(r=>r.Id).ThenBy(r=>r.TieId)
    };
    public Task<int> CountAsync(ReportQuery q,ReportScope s)=>Rows(db,q,s).CountAsync();
    public async Task<Page<ReportRow>> ReadAsync(ReportQuery q,ReportScope s)
    {
        var rows=Rows(db,q,s);var total=await rows.CountAsync();var f=q.Search;
        return new(await Ordered(rows,f.Sort).ReadPage(f.Page, f.PageSize).ToArrayAsync(),total,f.Page,f.PageSize);
    }
    public async Task<Reconciliation> ReconcileAsync(DateTimeOffset asOfUtc)
    {
        // Consistent read checkpoint, no writes, repair or mixed-time comparisons.
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var balance=await db.Database.SqlQueryRaw<int>("""
            WITH Ledger AS (SELECT CatalogItemId,StorageLocationId,SUM(SignedQuantity) Total FROM dbo.StockMovementLines GROUP BY CatalogItemId,StorageLocationId)
            SELECT COUNT(*) AS [Value] FROM dbo.StockBalances b FULL OUTER JOIN Ledger l ON l.CatalogItemId=b.CatalogItemId AND l.StorageLocationId=b.StorageLocationId
            WHERE b.Id IS NULL OR b.Quantity<>COALESCE(l.Total,0)
            """).ToArrayAsync();
        var duplicate=await db.AssetCustodies.Where(c=>c.ClosedAtUtc==null).GroupBy(c=>c.AssetId).Where(g=>g.Count()>1).CountAsync();
        var checkout=await db.Checkouts.CountAsync(h=>!db.EquipmentRequests.Any(r=>r.Id==h.RequestId&&r.AssetId==h.AssetId&&r.RequesterEmployeeId==h.EmployeeId&&r.DepartmentIdAtSubmission==h.DepartmentIdAtIssue
                &&((r.State==RequestState.Issued&&db.AssetCustodies.Any(c=>c.CheckoutId==h.Id&&c.ClosedAtUtc==null))
                ||(r.State==RequestState.Closed&&db.AssetCustodies.Any(c=>c.CheckoutId==h.Id&&c.ClosedAtUtc!=null&&db.ReturnRecords.Any(t=>t.CustodyId==c.Id))))))
            +await db.EquipmentRequests.CountAsync(r=>(r.State==RequestState.Issued||r.State==RequestState.Closed)&&!db.Checkouts.Any(h=>h.RequestId==r.Id))
            +await db.AssetCustodies.CountAsync(c=>!db.Checkouts.Any(h=>h.Id==c.CheckoutId&&h.AssetId==c.AssetId&&h.EmployeeId==c.EmployeeId&&h.DepartmentIdAtIssue==c.DepartmentIdAtIssue)
                ||(c.ClosedAtUtc==null&&db.ReturnRecords.Any(r=>r.CustodyId==c.Id)));
        var transfers=await db.StockMovements.CountAsync(m=>m.Type==Domain.Inventory.StockMovementType.Transfer
            &&(m.Lines.Count!=2||m.Lines.Sum(l=>l.SignedQuantity)!=0));
        await tx.CommitAsync();return new(asOfUtc,balance.Single(),duplicate,checkout,transfers);
    }
}
