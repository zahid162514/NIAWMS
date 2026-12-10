using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Requests;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Catalog;


using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Custody;
public sealed class CustodyStore(NiawmsDbContext db):ICustodyStore
{
    private void RequireTransaction(){if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Custody guards require the caller's transaction.");}
    public Task<Asset?> AssetAsync(Guid id,bool forUpdate=false)
    {
        if(forUpdate)RequireTransaction();
        var q=forUpdate?db.Assets.FromSqlInterpolated($"SELECT * FROM [Assets] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id}"):db.Assets.AsNoTracking();
        return q.SingleOrDefaultAsync(x=>x.Id==id);
    }
    public Task<AssetReferences?> ReferencesAsync(Guid assetId,Guid? receivingLocationId=null)=>(from a in db.Assets.AsNoTracking()
        join i in db.CatalogItems on a.CatalogItemId equals i.Id join c in db.Categories on i.CategoryId equals c.Id
        join l in db.StorageLocations on (receivingLocationId??a.LastStorageLocationId) equals l.Id join w in db.Warehouses on l.WarehouseId equals w.Id
        where a.Id==assetId select new AssetReferences(i.Id,c.Id,w.Id,l.Id,i.TrackingType,i.IsActive,c.IsActive,w.IsActive,l.IsActive)).SingleOrDefaultAsync();
    public Task<RequestPerson?> RequesterAsync(Guid employeeId)=>(from e in db.Employees.AsNoTracking() join d in db.Departments on e.DepartmentId equals d.Id
        join u in db.Users on e.UserId equals u.Id where e.Id==employeeId&&e.IsActive&&d.IsActive&&u.IsActive&&!u.MustChangePassword
        select new RequestPerson(e.Id,e.DepartmentId,e.DisplayName)).SingleOrDefaultAsync();
    public static IQueryable<AssetCustody> Scoped(IQueryable<AssetCustody> q,RequestScope s)=>q.Where(c=>c.EmployeeId==s.EmployeeId||s.ReadAll||(s.ReadDepartment&&c.DepartmentIdAtIssue==s.DepartmentId));
    public Task<bool> HasOpenCustodyAsync(Guid assetId)=>db.AssetCustodies.AnyAsync(c=>c.AssetId==assetId&&c.ClosedAtUtc==null);
    public Task<Guid?> OpenCustodyIdAsync(Guid assetId,RequestScope scope)=>Scoped(db.AssetCustodies.AsNoTracking(),scope).Where(c=>c.AssetId==assetId&&c.ClosedAtUtc==null).Select(c=>(Guid?)c.Id).SingleOrDefaultAsync();
    public Task<AssetCustody?> FindAsync(Guid id,RequestScope scope,bool forUpdate=false)
    {
        if(forUpdate)RequireTransaction();
        var q=forUpdate?db.AssetCustodies.FromSqlInterpolated($"SELECT * FROM [AssetCustodies] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id}"):db.AssetCustodies.AsNoTracking();
        return Scoped(q,scope).SingleOrDefaultAsync(c=>c.Id==id);
    }
    public Task<Checkout?> CheckoutAsync(Guid id)=>db.Checkouts.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==id);
    public async Task<CustodyDetails?> DetailsAsync(Guid id,RequestScope scope)
    {
        var custody=await FindAsync(id,scope);if(custody is null)return null;
        var checkout=await CheckoutAsync(custody.CheckoutId)??throw new InvalidOperationException("Missing custody checkout.");
        var r=await db.EquipmentRequests.AsNoTracking().SingleAsync(r=>r.Id==checkout.RequestId);
        var asset=await AssetAsync(custody.AssetId)??throw new InvalidOperationException("Missing custody asset.");
        var employee=await db.Employees.Where(e=>e.Id==custody.EmployeeId).Select(e=>e.DisplayName).SingleAsync();
        var department=await db.Departments.Where(d=>d.Id==custody.DepartmentIdAtIssue).Select(d=>d.Name).SingleAsync();
        var record=await db.ReturnRecords.AsNoTracking().SingleOrDefaultAsync(r=>r.CustodyId==id);
        var location=record is null?null:await db.StorageLocations.Where(l=>l.Id==record.ReceivingLocationId).Select(l=>l.Code+" · "+l.Name).SingleAsync();
        var fault=record is null?null:await db.MaintenanceTickets.Where(t=>t.SourceReturnId==record.Id).Select(t=>(Guid?)t.Id).SingleOrDefaultAsync();
        return new(custody,checkout,record,asset.AssetTag,employee,department,asset.ServiceStatus,asset.Condition,asset.RowVersion,r.RowVersion,location,fault,false);
    }
    public static IQueryable<CustodyRow> Rows(NiawmsDbContext context,RequestScope scope)=>from c in Scoped(context.AssetCustodies.AsNoTracking(),scope)
        join h in context.Checkouts on c.CheckoutId equals h.Id join a in context.Assets on c.AssetId equals a.Id
        join e in context.Employees on c.EmployeeId equals e.Id join d in context.Departments on c.DepartmentIdAtIssue equals d.Id
        select new CustodyRow(c.Id,a.AssetTag,e.DisplayName,d.Name,h.DueAtUtc,c.OpenedAtUtc,c.ClosedAtUtc,a.ServiceStatus){Id=c.Id,DueUtc=h.DueAtUtc,ClosedUtc=c.ClosedAtUtc};
    public async Task<Page<CustodyRow>> ListAsync(CustodySearch search,RequestScope scope,DateTimeOffset now)
    {
        var q=Rows(db,scope);if(!search.IncludeReturned)q=q.Where(c=>c.ClosedUtc==null);if(search.OverdueOnly)q=q.Where(c=>c.ClosedUtc==null&&c.DueUtc<now);
        return new(await q.OrderBy(c=>c.DueUtc).ThenBy(c=>c.Id).ReadPage(search.Page).ToArrayAsync(),await q.CountAsync(),search.Page);
    }
    public static IQueryable<RequestRow> ApprovedRequests(NiawmsDbContext context,Guid? assetId)=>from r in context.EquipmentRequests.AsNoTracking() join a in context.Assets on r.AssetId equals a.Id join e in context.Employees on r.RequesterEmployeeId equals e.Id
            join d in context.Departments on r.DepartmentIdAtSubmission equals (Guid?)d.Id
            where r.State==RequestState.Approved&&(assetId==null||r.AssetId==assetId)
            select new RequestRow(r.Id,a.AssetTag,e.DisplayName,d.Name,r.State,r.ExpectedReturnUtc,r.CreatedAtUtc){Id=r.Id,DueUtc=r.ExpectedReturnUtc};
    public async Task<Page<RequestRow>> ApprovedAsync(int page,Guid? assetId)
    {
        var q=ApprovedRequests(db,assetId);
        return new(await q.OrderBy(r=>r.DueUtc).ThenBy(r=>r.Id).ReadPage(page).ToArrayAsync(),await q.CountAsync(),page);
    }
    public async Task<IReadOnlyList<LocationChoice>> LocationsAsync()=>await (from l in db.StorageLocations.AsNoTracking() join w in db.Warehouses on l.WarehouseId equals w.Id
        where l.IsActive&&w.IsActive orderby w.Code,l.Code,l.Id select new LocationChoice(l.Id,w.Code+" / "+l.Code+" · "+l.Name)).Take(500).ToArrayAsync();
    public void Add(Checkout checkout)=>db.Checkouts.Add(checkout);
    public void Add(AssetCustody custody)=>db.AssetCustodies.Add(custody);
    public void Add(ReturnRecord record)=>db.ReturnRecords.Add(record);
    public void Touch(Asset asset,byte[] version)
    {
        RequireTransaction();CatalogRules.RequireVersion(asset.RowVersion,version);db.Entry(asset).Property(a=>a.RowVersion).OriginalValue=version;
        db.Entry(asset).Property(a=>a.UpdatedAtUtc).IsModified=true;
    }
    public void ExpectVersion(AssetCustody custody,byte[] version)
    {CatalogRules.RequireVersion(custody.RowVersion,version);db.Entry(custody).Property(c=>c.RowVersion).OriginalValue=version;}
}
