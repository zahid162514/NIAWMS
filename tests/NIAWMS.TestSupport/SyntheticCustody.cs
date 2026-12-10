using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
namespace NIAWMS.TestSupport;
public sealed partial class SyntheticWorkspace:ICustodyStore,IReturnFaultStore
{
    public Dictionary<Guid,Checkout> Checkouts {get;}=[];
    public Dictionary<Guid,AssetCustody> Custodies {get;}=[];
    public Dictionary<Guid,ReturnRecord> Returns {get;}=[];
    public Dictionary<Guid,MaintenanceTicket> Tickets {get;}=[];
    public Dictionary<Guid,ServiceAction> ServiceActions {get;}=[];
    public bool FailFaultStaging {get;set;}
    public Task<Asset?> AssetAsync(Guid id,bool forUpdate)=>Task.FromResult(Assets.GetValueOrDefault(id));
    public Task<AssetReferences?> ReferencesAsync(Guid assetId,Guid? receivingLocationId=null)
    {
        if(!Assets.TryGetValue(assetId,out var a)||!Locations.TryGetValue(receivingLocationId??a.LastStorageLocationId,out var l))return Task.FromResult<AssetReferences?>(null);
        var i=Items[a.CatalogItemId];var c=Categories[i.CategoryId];var w=Warehouses[l.WarehouseId];
        return Task.FromResult<AssetReferences?>(new(i.Id,c.Id,w.Id,l.Id,i.TrackingType,i.IsActive,c.IsActive,w.IsActive,l.IsActive));
    }
    public Task<RequestPerson?> RequesterAsync(Guid id)=>Task.FromResult(Employees.Where(e=>e.Id==id&&e.IsActive&&Departments.Any(d=>d.Id==e.DepartmentId&&d.IsActive)).Select(e=>new RequestPerson(e.Id,e.DepartmentId,e.DisplayName)).SingleOrDefault());
    private IEnumerable<AssetCustody> ScopedCustodies(RequestScope s)=>Custodies.Values.Where(c=>c.EmployeeId==s.EmployeeId||s.ReadAll||(s.ReadDepartment&&c.DepartmentIdAtIssue==s.DepartmentId));
    public Task<bool> HasOpenCustodyAsync(Guid assetId)=>Task.FromResult(Custodies.Values.Any(c=>c.AssetId==assetId&&c.ClosedAtUtc is null));
    public Task<Guid?> OpenCustodyIdAsync(Guid assetId,RequestScope scope)=>Task.FromResult(ScopedCustodies(scope).Where(c=>c.AssetId==assetId&&c.ClosedAtUtc is null).Select(c=>(Guid?)c.Id).SingleOrDefault());
    Task<AssetCustody?> ICustodyStore.FindAsync(Guid id,RequestScope scope,bool forUpdate)=>Task.FromResult(ScopedCustodies(scope).SingleOrDefault(c=>c.Id==id));
    public Task<Checkout?> CheckoutAsync(Guid id)=>Task.FromResult(Checkouts.GetValueOrDefault(id));
    Task<CustodyDetails?> ICustodyStore.DetailsAsync(Guid id,RequestScope scope)
    {
        var c=ScopedCustodies(scope).SingleOrDefault(c=>c.Id==id);if(c is null)return Task.FromResult<CustodyDetails?>(null);
        var h=Checkouts[c.CheckoutId];var a=Assets[c.AssetId];var r=Returns.Values.SingleOrDefault(r=>r.CustodyId==id);
        return Task.FromResult<CustodyDetails?>(new(c,h,r,a.AssetTag,Employees.Single(e=>e.Id==c.EmployeeId).DisplayName,Departments.Single(d=>d.Id==c.DepartmentIdAtIssue).Name,
            a.ServiceStatus,a.Condition,a.RowVersion,Requests[h.RequestId].RowVersion,r is null?null:Locations[r.ReceivingLocationId].Name,r is null?null:Tickets.Values.SingleOrDefault(t=>t.SourceReturnId==r.Id)?.Id,false));
    }
    public Task<Page<CustodyRow>> ListAsync(CustodySearch search,RequestScope scope,DateTimeOffset now)
    {
        var q=ScopedCustodies(scope).Where(c=>(search.IncludeReturned||c.ClosedAtUtc is null)&&(!search.OverdueOnly||(c.ClosedAtUtc is null&&Checkouts[c.CheckoutId].DueAtUtc<now)))
            .Select(c=>new CustodyRow(c.Id,Assets[c.AssetId].AssetTag,Employees.Single(e=>e.Id==c.EmployeeId).DisplayName,Departments.Single(d=>d.Id==c.DepartmentIdAtIssue).Name,
                Checkouts[c.CheckoutId].DueAtUtc,c.OpenedAtUtc,c.ClosedAtUtc,Assets[c.AssetId].ServiceStatus)).OrderBy(c=>c.DueUtc).ThenBy(c=>c.Id).ToArray();
        return Task.FromResult(new Page<CustodyRow>(q.Skip((search.Page-1)*25).Take(25).ToArray(),q.Length,search.Page));
    }
    public Task<Page<RequestRow>> ApprovedAsync(int page,Guid? assetId)
    {
        var q=Requests.Values.Where(r=>r.State==RequestState.Approved&&(assetId is null||r.AssetId==assetId)).Select(r=>new RequestRow(r.Id,Assets[r.AssetId].AssetTag,
            Employees.Single(e=>e.Id==r.RequesterEmployeeId).DisplayName,Departments.Single(d=>d.Id==r.DepartmentIdAtSubmission).Name,r.State,r.ExpectedReturnUtc,r.CreatedAtUtc)).OrderBy(r=>r.DueUtc).ThenBy(r=>r.Id).ToArray();
        return Task.FromResult(new Page<RequestRow>(q.Skip((page-1)*25).Take(25).ToArray(),q.Length,page));
    }
    public Task<IReadOnlyList<LocationChoice>> LocationsAsync()=>Task.FromResult<IReadOnlyList<LocationChoice>>(Locations.Values.Where(l=>l.IsActive&&Warehouses[l.WarehouseId].IsActive).OrderBy(l=>l.Code).Take(500).Select(l=>new LocationChoice(l.Id,l.Code+" · "+l.Name)).ToArray());
    public void Add(Checkout checkout)=>Checkouts.Add(checkout.Id,checkout);
    public void Add(AssetCustody custody){custody.RowVersion=Next();Custodies.Add(custody.Id,custody);}
    public void Add(ReturnRecord record)=>Returns.Add(record.Id,record);
    public void Touch(Asset asset,byte[] version){CatalogRules.RequireVersion(asset.RowVersion,version);asset.RowVersion=Next();}
    public void ExpectVersion(AssetCustody custody,byte[] version){CatalogRules.RequireVersion(custody.RowVersion,version);custody.RowVersion=Next();}
    public void RequireTransaction(){if(gate.CurrentCount!=0)throw new InvalidOperationException("Synthetic operation gate required; this is not SQL transaction proof.");}
    public Task<bool> HasOpenFaultsAsync(Guid assetId)=>Task.FromResult(Tickets.Values.Any(t=>t.AssetId==assetId&&t.State!=TicketState.Closed));
    public void Add(MaintenanceTicket ticket){ticket.RowVersion=Next();Tickets.Add(ticket.Id,ticket);}
    public void Add(ServiceAction action){if(FailFaultStaging)throw new IOException("Synthetic failure after ticket staging");ServiceActions.Add(action.Id,action);}
}
