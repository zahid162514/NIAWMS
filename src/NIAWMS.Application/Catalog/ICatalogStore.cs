using NIAWMS.Application.Common.Pagination;
using NIAWMS.Domain.Catalog;

namespace NIAWMS.Application.Catalog;

// Persistence belongs to Infrastructure. No IQueryable/DbContext crosses this boundary.
public interface ICatalogStore
{
    Task<CatalogLookups> LookupsAsync();
    Task<Page<ItemRow>> ItemsAsync(ItemSearch search);
    Task<Page<AssetRow>> AssetsAsync(AssetSearch search);
    Task<CatalogItem?> ItemAsync(Guid id);
    Task<Asset?> AssetAsync(Guid id);
    Task<Category?> CategoryAsync(Guid id);
    Task<Warehouse?> WarehouseAsync(Guid id);
    Task<StorageLocation?> LocationAsync(Guid id);
    Task<Asset?> AssetByTagAsync(string tag);
    Task<AssetUse> UseAsync(Guid assetId,Guid? employeeId,bool readAll,bool readDepartment);
    Task<bool> CodeExistsAsync(MasterKind kind,string code,Guid? excluding,Guid? warehouseId);
    Task<bool> ItemCodeExistsAsync(string code,Guid? excluding);
    Task<bool> ItemHasReferencesAsync(Guid id);
    Task<bool> CategoryHasActiveItemsAsync(Guid id);
    Task<bool> WarehouseHasLocationsAsync(Guid id);
    Task<bool> LocationHasActiveAssetsAsync(Guid id);
    Task<bool> LocationHasStockAsync(Guid id);
    Task<int> WarehouseCountAsync();
    Task<IReadOnlyList<AssetHistory>> HistoryAsync(Guid id);
    Task GuardAsync(IEnumerable<Guid> categoryIds,IEnumerable<Guid> itemIds,IEnumerable<Guid> warehouseIds,IEnumerable<Guid> locationIds);
    void Add(Category value); void Add(Warehouse value); void Add(StorageLocation value); void Add(CatalogItem value); void Add(Asset value);
    void ExpectVersion(CatalogMaster entity,byte[] version);
    void ExpectVersion(Asset entity,byte[] version);
}

