using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;

using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.TestSupport;
public sealed partial class SyntheticWorkspace:IRequestStore
{
    public Dictionary<Guid,EquipmentRequest> Requests {get;}=[];
    public Dictionary<Guid,ApprovalDecision> Decisions {get;}=[];
    public Task<RequestPerson?> PersonAsync(Guid userId)=>Task.FromResult(Employees.Where(e=>e.UserId==userId&&e.IsActive&&Departments.Any(d=>d.Id==e.DepartmentId&&d.IsActive)).Select(e=>new RequestPerson(e.Id,e.DepartmentId,e.DisplayName)).SingleOrDefault());
    private IEnumerable<EquipmentRequest> Scoped(RequestScope s)=>Requests.Values.Where(r=>r.RequesterEmployeeId==s.EmployeeId||(r.SubmittedAtUtc!=null&&(s.ReadAll||(s.ReadDepartment&&r.DepartmentIdAtSubmission==s.DepartmentId))));
    public Task<EquipmentRequest?> FindAsync(Guid id,RequestScope scope,bool forUpdate=false)=>Task.FromResult(Scoped(scope).SingleOrDefault(x=>x.Id==id));
    public async Task<RequestDetails?> DetailsAsync(Guid id,RequestScope scope)
    {
        var r=await FindAsync(id,scope);if(r is null)return null;var decision=Decisions.Values.SingleOrDefault(d=>d.RequestId==id);
        return new(r,Assets[r.AssetId].AssetTag,Employees.Single(e=>e.Id==r.RequesterEmployeeId).DisplayName,
            Departments.SingleOrDefault(d=>d.Id==r.DepartmentIdAtSubmission)?.Name??"Not submitted",decision,decision is null?null:Employees.Single(e=>e.Id==decision.ReviewerEmployeeId).DisplayName,false,false,false,false)
            {CustodyId=Custodies.Values.SingleOrDefault(c=>Checkouts[c.CheckoutId].RequestId==id)?.Id};
    }
    public Task<Page<RequestRow>> ListAsync(RequestSearch search,RequestScope scope)
    {
        var q=Scoped(scope);
        if(search.Queue)q=q.Where(r=>r.State==RequestState.Submitted&&r.DepartmentIdAtSubmission==scope.DepartmentId&&r.RequesterEmployeeId!=scope.EmployeeId);
        else if(search.Mine)q=q.Where(r=>r.RequesterEmployeeId==scope.EmployeeId);
        var rows=q.OrderByDescending(r=>r.CreatedAtUtc).ThenByDescending(r=>r.Id).Select(r=>new RequestRow(r.Id,Assets[r.AssetId].AssetTag,Employees.Single(e=>e.Id==r.RequesterEmployeeId).DisplayName,
            Departments.SingleOrDefault(d=>d.Id==r.DepartmentIdAtSubmission)?.Name??"Not submitted",r.State,r.ExpectedReturnUtc,r.CreatedAtUtc)).ToArray();
        return Task.FromResult(new Page<RequestRow>(rows.Skip((search.Page-1)*25).Take(25).ToArray(),rows.Length,search.Page));
    }
    private bool Eligible(Guid id)=>Assets.TryGetValue(id,out var a)&&a.IsActive&&a.ServiceStatus==ServiceStatus.InService&&Items[a.CatalogItemId] is {IsActive:true,TrackingType:TrackingType.Serialized} i&&Categories[i.CategoryId].IsActive;
    public Task<bool> EligibleAssetAsync(Guid id,bool forUpdate=false)=>Task.FromResult(Eligible(id));
    Task<RequestAsset?> IRequestStore.AssetAsync(Guid id)=>Task.FromResult(Eligible(id)?new RequestAsset(id,Assets[id].AssetTag,Items[Assets[id].CatalogItemId].Name,Assets[id].Make,Assets[id].Model):null);
    Task<Page<RequestAsset>> IRequestStore.AssetsAsync(string? term,int page)
    {
        var q=Assets.Values.Where(a=>Eligible(a.Id)).Select(a=>new RequestAsset(a.Id,a.AssetTag,Items[a.CatalogItemId].Name,a.Make,a.Model))
            .Where(a=>string.IsNullOrEmpty(term)||(a.Tag+" "+a.Item+" "+a.Make+" "+a.Model).Contains(term,StringComparison.OrdinalIgnoreCase)).OrderBy(a=>a.Tag).ThenBy(a=>a.Id).ToArray();
        return Task.FromResult(new Page<RequestAsset>(q.Skip((page-1)*25).Take(25).ToArray(),q.Length,page));
    }
    public void Add(EquipmentRequest request){request.RowVersion=Next();Requests.Add(request.Id,request);}
    public void Add(ApprovalDecision decision)=>Decisions.Add(decision.Id,decision);
    public void ExpectVersion(EquipmentRequest request,byte[] version){request.Expect(version);request.RowVersion=Next();}
}
