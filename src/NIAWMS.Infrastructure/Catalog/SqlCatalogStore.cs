using NIAWMS.Application.Common.Pagination;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Catalog;
using NIAWMS.Domain.Catalog;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Catalog;

public sealed class SqlCatalogStore(NiawmsDbContext db,NIAWMS.Application.Inventory.IReferenceGuard guard) : ICatalogStore
{
    public async Task<CatalogLookups> LookupsAsync() => new(
        await db.Categories.AsNoTracking().OrderBy(x=>x.Code).Take(500).Select(x=>new NamedOption(x.Id,x.Code,x.Name,x.IsActive,Convert.ToBase64String(x.RowVersion))).ToListAsync(),
        await db.Warehouses.AsNoTracking().OrderBy(x=>x.Code).Take(500).Select(x=>new NamedOption(x.Id,x.Code,x.Name,x.IsActive,Convert.ToBase64String(x.RowVersion))).ToListAsync(),
        await db.StorageLocations.AsNoTracking().OrderBy(x=>x.Code).Take(500).Select(x=>new LocationOption(x.Id,x.WarehouseId,x.Code,x.Name,x.IsActive,Convert.ToBase64String(x.RowVersion))).ToListAsync(),
        await (from i in db.CatalogItems.AsNoTracking() join c in db.Categories on i.CategoryId equals c.Id
               orderby i.Code select new ItemRow(i.Id,i.Code,i.Name,i.CategoryId,c.Name,i.TrackingType,i.UnitCode,i.IsActive,Convert.ToBase64String(i.RowVersion))).Take(500).ToListAsync(),false);

    public async Task<Page<ItemRow>> ItemsAsync(ItemSearch search)
    {
        var query=db.CatalogItems.AsNoTracking().AsQueryable();
        if(!search.IncludeInactive) query=query.Where(x=>x.IsActive);
        if(search.TrackingType is {} tracking) query=query.Where(x=>x.TrackingType==tracking);
        if(!string.IsNullOrWhiteSpace(search.Term)) query=query.Where(x=>x.Code.Contains(search.Term) || x.Name.Contains(search.Term));
        var total=await query.CountAsync();
        var rows=await (from i in query join c in db.Categories on i.CategoryId equals c.Id orderby i.Code,i.Id
            select new ItemRow(i.Id,i.Code,i.Name,i.CategoryId,c.Name,i.TrackingType,i.UnitCode,i.IsActive,Convert.ToBase64String(i.RowVersion)))
            .ReadPage(search.Page).ToListAsync();
        return new(rows,total,search.Page);
    }
    public async Task<Page<AssetRow>> AssetsAsync(AssetSearch search)
    {
        var query=db.Assets.AsNoTracking().AsQueryable();
        if(!search.IncludeArchived) query=query.Where(x=>x.IsActive);
        if(search.ItemId is {} itemId) query=query.Where(x=>x.CatalogItemId==itemId);
        if(!string.IsNullOrWhiteSpace(search.Term)) query=query.Where(x=>x.AssetTag.Contains(search.Term) || x.Make.Contains(search.Term) || x.Model.Contains(search.Term));
        var total=await query.CountAsync();
        var rows=await (from a in query join i in db.CatalogItems on a.CatalogItemId equals i.Id orderby a.AssetTag,a.Id
            select new AssetRow(a.Id,a.AssetTag,i.Name,a.Make,a.Model,a.IsActive,a.ServiceStatus))
            .ReadPage(search.Page).ToListAsync();
        return new(rows,total,search.Page);
    }
    public Task<CatalogItem?> ItemAsync(Guid id) => db.CatalogItems.SingleOrDefaultAsync(x=>x.Id==id);
    public Task<Asset?> AssetAsync(Guid id) => db.Assets.SingleOrDefaultAsync(x=>x.Id==id);
    public Task<Category?> CategoryAsync(Guid id) => db.Categories.SingleOrDefaultAsync(x=>x.Id==id);
    public Task<Warehouse?> WarehouseAsync(Guid id) => db.Warehouses.SingleOrDefaultAsync(x=>x.Id==id);
    public Task<StorageLocation?> LocationAsync(Guid id) => db.StorageLocations.SingleOrDefaultAsync(x=>x.Id==id);
    public Task<Asset?> AssetByTagAsync(string tag) => db.Assets.SingleOrDefaultAsync(x=>x.AssetTag==tag);
    public async Task<AssetUse> UseAsync(Guid assetId,Guid? employeeId,bool readAll,bool readDepartment)
    {
        var departmentId=readDepartment?await db.Employees.Where(e=>e.Id==employeeId&&e.IsActive&&db.Departments.Any(d=>d.Id==e.DepartmentId&&d.IsActive)).Select(e=>(Guid?)e.DepartmentId).SingleOrDefaultAsync():null;
        var open=db.AssetCustodies.AsNoTracking().Where(c=>c.AssetId==assetId&&c.ClosedAtUtc==null);
        var scoped=from c in open where readAll||c.EmployeeId==employeeId||(readDepartment&&departmentId!=null&&c.DepartmentIdAtIssue==departmentId)
            join e in db.Employees on c.EmployeeId equals e.Id join h in db.Checkouts on c.CheckoutId equals h.Id
            select new {c.Id,e.DisplayName,h.DueAtUtc};
        var data=await scoped.SingleOrDefaultAsync();
        var catalogActive=await (from a in db.Assets join i in db.CatalogItems on a.CatalogItemId equals i.Id join c in db.Categories on i.CategoryId equals c.Id
            where a.Id==assetId&&i.IsActive&&c.IsActive&&i.TrackingType==TrackingType.Serialized select a.Id).AnyAsync();
        return new(await open.AnyAsync(),await db.MaintenanceTickets.AnyAsync(t=>t.AssetId==assetId&&t.State!=NIAWMS.Domain.Maintenance.TicketState.Closed),catalogActive,data?.Id,data?.DisplayName,data?.DueAtUtc);
    }
    public Task<bool> CodeExistsAsync(MasterKind kind,string code,Guid? excluding,Guid? warehouseId) => kind switch
    {
        MasterKind.Category=>db.Categories.AnyAsync(x=>x.Code==code && x.Id!=excluding),
        MasterKind.Warehouse=>db.Warehouses.AnyAsync(x=>x.Code==code && x.Id!=excluding),
        _=>db.StorageLocations.AnyAsync(x=>x.Code==code && x.WarehouseId==warehouseId && x.Id!=excluding)
    };
    public Task<bool> ItemCodeExistsAsync(string code,Guid? excluding) => db.CatalogItems.AnyAsync(x=>x.Code==code && x.Id!=excluding);
    public async Task<bool> ItemHasReferencesAsync(Guid id) => await db.Assets.AnyAsync(x=>x.CatalogItemId==id)
        || await db.StockBalances.AnyAsync(x=>x.CatalogItemId==id) || await db.StockMovementLines.AnyAsync(x=>x.CatalogItemId==id)
        || await db.InventoryCounts.AnyAsync(x=>x.CatalogItemId==id) || await db.AdjustmentProposals.AnyAsync(x=>x.CatalogItemId==id);
    public Task<bool> CategoryHasActiveItemsAsync(Guid id) => db.CatalogItems.AnyAsync(x=>x.CategoryId==id && x.IsActive);
    public Task<bool> WarehouseHasLocationsAsync(Guid id) => db.StorageLocations.AnyAsync(x=>x.WarehouseId==id);
    public Task<bool> LocationHasActiveAssetsAsync(Guid id) => db.Assets.AnyAsync(x=>x.LastStorageLocationId==id && x.IsActive);
    public Task<bool> LocationHasStockAsync(Guid id) => db.StockBalances.AnyAsync(x=>x.StorageLocationId==id&&x.Quantity>0);
    public Task<int> WarehouseCountAsync() => db.Warehouses.CountAsync();
    public async Task<IReadOnlyList<AssetHistory>> HistoryAsync(Guid id) => await db.AuditEvents.AsNoTracking()
        .Where(x=>x.EntityType=="Asset" && x.EntityId==id).OrderByDescending(x=>x.AtUtc).ThenBy(x=>x.Id).Take(50)
        .Select(x=>new AssetHistory(x.AtUtc,x.Action,x.Reason)).ToListAsync();
    public Task GuardAsync(IEnumerable<Guid> categoryIds,IEnumerable<Guid> itemIds,IEnumerable<Guid> warehouseIds,IEnumerable<Guid> locationIds)
        => guard.GuardAsync(categoryIds,itemIds,warehouseIds,locationIds);
    public void Add(Category value)=>db.Categories.Add(value);
    public void Add(Warehouse value)=>db.Warehouses.Add(value);
    public void Add(StorageLocation value)=>db.StorageLocations.Add(value);
    public void Add(CatalogItem value)=>db.CatalogItems.Add(value);
    public void Add(Asset value)=>db.Assets.Add(value);
    public void ExpectVersion(CatalogMaster entity,byte[] version)=>db.Entry(entity).Property(x=>x.RowVersion).OriginalValue=version;
    public void ExpectVersion(Asset entity,byte[] version)=>db.Entry(entity).Property(x=>x.RowVersion).OriginalValue=version;
}


