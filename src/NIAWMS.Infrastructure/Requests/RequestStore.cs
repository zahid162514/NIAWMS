using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Requests;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Catalog;

using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Requests;
public sealed class RequestStore(NiawmsDbContext db):IRequestStore
{
    public Task<RequestPerson?> PersonAsync(Guid userId)=>(from e in db.Employees.AsNoTracking()
        join d in db.Departments on e.DepartmentId equals d.Id join u in db.Users on e.UserId equals u.Id
        where e.UserId==userId&&e.IsActive&&d.IsActive&&u.IsActive&&!u.MustChangePassword
        select new RequestPerson(e.Id,e.DepartmentId,e.DisplayName)).SingleOrDefaultAsync();
    public static IQueryable<EquipmentRequest> Scoped(IQueryable<EquipmentRequest> query,RequestScope s)=>query.Where(r=>r.RequesterEmployeeId==s.EmployeeId
        ||(r.SubmittedAtUtc!=null&&(s.ReadAll||(s.ReadDepartment&&r.DepartmentIdAtSubmission==s.DepartmentId))));
    public Task<EquipmentRequest?> FindAsync(Guid id,RequestScope scope,bool forUpdate=false)
    {
        if(forUpdate&&db.Database.CurrentTransaction is null)throw new InvalidOperationException("Request lock requires transaction.");
        var query=forUpdate?db.EquipmentRequests.FromSqlInterpolated($"SELECT * FROM [EquipmentRequests] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id}")
            :db.EquipmentRequests.AsNoTracking();
        return Scoped(query,scope).SingleOrDefaultAsync(x=>x.Id==id);
    }
    public static IQueryable<RequestRow> Rows(NiawmsDbContext context,RequestScope scope)=>from r in Scoped(context.EquipmentRequests.AsNoTracking(),scope)
        join a in context.Assets on r.AssetId equals a.Id join e in context.Employees on r.RequesterEmployeeId equals e.Id
        join d in context.Departments on r.DepartmentIdAtSubmission equals (Guid?)d.Id into departments from d in departments.DefaultIfEmpty()
        select new RequestRow(r.Id,a.AssetTag,e.DisplayName,d==null?"Not submitted":d.Name,r.State,r.ExpectedReturnUtc,r.CreatedAtUtc){Id=r.Id,CreatedUtc=r.CreatedAtUtc};
    public async Task<Page<RequestRow>> ListAsync(RequestSearch search,RequestScope scope)
    {
        var ids=Scoped(db.EquipmentRequests.AsNoTracking(),scope);
        if(search.Queue)ids=ids.Where(r=>r.State==RequestState.Submitted&&r.DepartmentIdAtSubmission==scope.DepartmentId&&r.RequesterEmployeeId!=scope.EmployeeId);
        else if(search.Mine)ids=ids.Where(r=>r.RequesterEmployeeId==scope.EmployeeId);
        var query=Rows(db,scope).Where(r=>ids.Select(x=>x.Id).Contains(r.Id));
        var total=await query.CountAsync();var rows=await query.OrderByDescending(r=>r.CreatedUtc).ThenByDescending(r=>r.Id).ReadPage(search.Page).ToArrayAsync();
        return new(rows,total,search.Page);
    }
    public async Task<RequestDetails?> DetailsAsync(Guid id,RequestScope scope)
    {
        var r=await FindAsync(id,scope);if(r is null)return null;
        var row=await Rows(db,scope).SingleAsync(x=>x.Id==id);
        var decision=await db.ApprovalDecisions.AsNoTracking().SingleOrDefaultAsync(x=>x.RequestId==id);
        var reviewer=decision is null?null:await db.Employees.Where(e=>e.Id==decision.ReviewerEmployeeId).Select(e=>e.DisplayName).SingleAsync();
        var custody=await (from c in db.AssetCustodies join h in db.Checkouts on c.CheckoutId equals h.Id where h.RequestId==id select (Guid?)c.Id).SingleOrDefaultAsync();
        return new(r,row.Asset,row.Requester,row.Department,decision,reviewer,false,false,false,false){CustodyId=custody};
    }
    public static IQueryable<RequestAsset> Eligible(NiawmsDbContext context)=>from a in context.Assets.AsNoTracking() join i in context.CatalogItems on a.CatalogItemId equals i.Id
        join c in context.Categories on i.CategoryId equals c.Id
        where a.IsActive&&a.ServiceStatus==ServiceStatus.InService&&i.IsActive&&i.TrackingType==TrackingType.Serialized&&c.IsActive
        select new RequestAsset(a.Id,a.AssetTag,i.Name,a.Make,a.Model){Id=a.Id,Tag=a.AssetTag,Item=i.Name,Make=a.Make,Model=a.Model};
    public async Task<Page<RequestAsset>> AssetsAsync(string? term,int page)
    {
        var q=Eligible(db);if(!string.IsNullOrWhiteSpace(term))q=q.Where(a=>a.Tag.Contains(term)||a.Item.Contains(term)||a.Make.Contains(term)||a.Model.Contains(term));
        return new(await q.OrderBy(a=>a.Tag).ThenBy(a=>a.Id).ReadPage(page).ToArrayAsync(),await q.CountAsync(),page);
    }
    public Task<RequestAsset?> AssetAsync(Guid id)=>Eligible(db).SingleOrDefaultAsync(a=>a.Id==id);
    public async Task<bool> EligibleAssetAsync(Guid id,bool forUpdate=false)
    {
        if(forUpdate)
        {
            if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Asset lock requires transaction.");
            await db.Assets.FromSqlInterpolated($"SELECT * FROM [Assets] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id}").AsNoTracking().ToListAsync();
        }
        return await Eligible(db).AnyAsync(a=>a.Id==id);
    }
    public void Add(EquipmentRequest request)=>db.EquipmentRequests.Add(request);
    public void Add(ApprovalDecision decision)=>db.ApprovalDecisions.Add(decision);
    public void ExpectVersion(EquipmentRequest request,byte[] version)
    {
        request.Expect(version);db.Entry(request).Property(x=>x.RowVersion).OriginalValue=version;
        // An identical draft save must still participate in optimistic concurrency.
        db.Entry(request).Property(x=>x.UpdatedAtUtc).IsModified=true;
    }
}
