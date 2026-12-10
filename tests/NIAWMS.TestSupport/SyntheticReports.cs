using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Reporting;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
namespace NIAWMS.TestSupport;
public sealed partial class SyntheticWorkspace:IReportStore
{
    private IEnumerable<ReportRow> ReportRows(ReportQuery q,ReportScope s)
    {
        var f=q.Search;IEnumerable<ReportRow> rows;
        switch(f.Kind)
        {
            case ReportKind.Assets:
                var assets=Assets.Values.Where(a=>a.IsActive);
                if(f.View==ReportView.Available)assets=assets.Where(a=>Eligible(a.Id)&&a.Condition is AssetCondition.Good or AssetCondition.Fair
                    &&!Custodies.Values.Any(c=>c.AssetId==a.Id&&c.ClosedAtUtc==null)&&!Tickets.Values.Any(t=>t.AssetId==a.Id&&t.State!=TicketState.Closed));
                if(f.View==ReportView.Service)assets=assets.Where(a=>a.ServiceStatus!=ServiceStatus.InService||Tickets.Values.Any(t=>t.AssetId==a.Id&&t.State!=TicketState.Closed));
                rows=assets.Select(a=>new ReportRow{Id=a.Id,Title=a.AssetTag,Detail=Items[a.CatalogItemId].Name,Status=a.ServiceStatus.ToString(),AtUtc=a.UpdatedAtUtc});break;
            case ReportKind.Assignments:
                var custody=Custodies.Values.Where(c=>s.Records.ReadAll||c.EmployeeId==s.Records.EmployeeId||s.Records.ReadDepartment&&c.DepartmentIdAtIssue==s.Records.DepartmentId);
                if(f.View is ReportView.Open or ReportView.Overdue)custody=custody.Where(c=>c.ClosedAtUtc==null);
                if(f.View==ReportView.Overdue)custody=custody.Where(c=>Checkouts[c.CheckoutId].DueAtUtc<q.AsOfUtc);
                rows=custody.Select(c=>new ReportRow{Id=c.Id,Title=Assets[c.AssetId].AssetTag,Detail=Employees.Single(e=>e.Id==c.EmployeeId).DisplayName+" · "+Departments.Single(d=>d.Id==c.DepartmentIdAtIssue).Name,Status=c.ClosedAtUtc==null?"Open":"Returned",AtUtc=Checkouts[c.CheckoutId].DueAtUtc});break;
            case ReportKind.Requests:
                var requests=Scoped(s.Requests);
                if(f.View==ReportView.Mine)requests=requests.Where(r=>r.RequesterEmployeeId==s.Records.EmployeeId);
                if(f.View==ReportView.Submitted)requests=requests.Where(r=>r.State==RequestState.Submitted);
                if(f.View==ReportView.Approved)requests=requests.Where(r=>r.State==RequestState.Approved);
                if(f.View==ReportView.Pending)requests=requests.Where(r=>s.Reviewer&&r.State==RequestState.Submitted&&r.DepartmentIdAtSubmission==s.Records.DepartmentId&&r.RequesterEmployeeId!=s.Records.EmployeeId);
                rows=requests.Select(r=>new ReportRow{Id=r.Id,Title=Assets[r.AssetId].AssetTag,Detail=Employees.Single(e=>e.Id==r.RequesterEmployeeId).DisplayName,Status=r.State.ToString(),AtUtc=r.CreatedAtUtc});break;
            case ReportKind.Balances:
                rows=Balances.Values.Where(b=>f.View!=ReportView.Zero||b.Quantity==0&&Items[b.CatalogItemId].IsActive&&Categories[Items[b.CatalogItemId].CategoryId].IsActive&&Locations[b.StorageLocationId].IsActive&&Warehouses[Locations[b.StorageLocationId].WarehouseId].IsActive&&Items[b.CatalogItemId].TrackingType==TrackingType.Quantity).Select(b=>new ReportRow{Id=b.Id,Title=Items[b.CatalogItemId].Code+" · "+Items[b.CatalogItemId].Name,Detail=Warehouses[Locations[b.StorageLocationId].WarehouseId].Code+" / "+Locations[b.StorageLocationId].Code,Status="On hand",Quantity=b.Quantity,Unit=Items[b.CatalogItemId].UnitCode,AtUtc=b.UpdatedAtUtc});break;
            case ReportKind.Movements:
                rows=Movements.Values.Where(m=>m.PostedAtUtc>=q.FromUtc&&m.PostedAtUtc<q.ToUtc).SelectMany(m=>m.Lines.Select(l=>new ReportRow{Id=m.Id,TieId=l.Id,Title=Items[l.CatalogItemId].Code+" · "+Locations[l.StorageLocationId].Code,Detail=m.Reference,Status=m.Type.ToString(),Quantity=l.SignedQuantity,Unit=l.UnitCode,AtUtc=m.PostedAtUtc}));break;
            default:
                var audit=Audit.Where(a=>a.AtUtc>=q.FromUtc&&a.AtUtc<q.ToUtc);
                if(f.Kind==ReportKind.AssetHistory)audit=audit.Where(a=>a.EntityType=="Asset"&&a.EntityId==f.AssetId);
                else audit=audit.Where(a=>(a.EntityType is "Account" or "Security" or "Department" or "Employee")?!s.OperationalAudit:s.OperationalAudit);
                rows=audit.Select(a=>new ReportRow{Id=a.Id,Title=a.Action,Detail=a.EntityType+" · "+a.EntityId+" · actor "+a.ActorId+" · "+(a.Reason??""),Status=a.Outcome,AtUtc=a.AtUtc,ActorId=a.ActorId,RecordId=a.EntityId,RecordType=a.EntityType,Reason=a.Reason});break;
        }
        return rows.Where(r=>string.IsNullOrEmpty(f.Term)||r.Title.Contains(f.Term,StringComparison.OrdinalIgnoreCase)||r.Detail.Contains(f.Term,StringComparison.OrdinalIgnoreCase));
    }
    public Task<int> CountAsync(ReportQuery q,ReportScope s)=>Task.FromResult(ReportRows(q,s).Count());
    public Task<Page<ReportRow>> ReadAsync(ReportQuery q,ReportScope s)
    {
        var rows=ReportRows(q,s).ToArray();var f=q.Search;
        var sorted=f.Sort switch{"newest"=>rows.OrderByDescending(r=>r.AtUtc).ThenBy(r=>r.Id).ThenBy(r=>r.TieId),"oldest"=>rows.OrderBy(r=>r.AtUtc).ThenBy(r=>r.Id).ThenBy(r=>r.TieId),_=>rows.OrderBy(r=>r.Title).ThenBy(r=>r.Id).ThenBy(r=>r.TieId)};
        return Task.FromResult(new Page<ReportRow>(sorted.Skip((f.Page-1)*f.PageSize).Take(f.PageSize).ToArray(),rows.Length,f.Page,f.PageSize));
    }
    public Task<Reconciliation> ReconcileAsync(DateTimeOffset asOfUtc)=>ExecuteAsync(()=>
    {
        var sums=Movements.Values.SelectMany(m=>m.Lines).GroupBy(l=>(l.CatalogItemId,l.StorageLocationId)).ToDictionary(g=>g.Key,g=>g.Sum(l=>l.SignedQuantity));
        var mismatches=Balances.Keys.Union(sums.Keys).Count(k=>!Balances.ContainsKey(k)||Balances[k].Quantity!=sums.GetValueOrDefault(k));
        var duplicate=Custodies.Values.Where(c=>c.ClosedAtUtc==null).GroupBy(c=>c.AssetId).Count(g=>g.Count()>1);
        var bad=Checkouts.Values.Count(h=>!Requests.TryGetValue(h.RequestId,out var r)||r.AssetId!=h.AssetId||r.RequesterEmployeeId!=h.EmployeeId||r.DepartmentIdAtSubmission!=h.DepartmentIdAtIssue
            ||!(r.State==RequestState.Issued&&Custodies.Values.Any(c=>c.CheckoutId==h.Id&&c.ClosedAtUtc==null)||r.State==RequestState.Closed&&Custodies.Values.Any(c=>c.CheckoutId==h.Id&&c.ClosedAtUtc!=null&&Returns.Values.Any(t=>t.CustodyId==c.Id))))
            +Requests.Values.Count(r=>r.State is RequestState.Issued or RequestState.Closed&&!Checkouts.Values.Any(h=>h.RequestId==r.Id));
        return Task.FromResult(new Reconciliation(asOfUtc,mismatches,duplicate,bad,Movements.Values.Count(m=>m.Type==Domain.Inventory.StockMovementType.Transfer&&(m.Lines.Count!=2||m.Lines.Sum(l=>l.SignedQuantity)!=0))));
    });
}
