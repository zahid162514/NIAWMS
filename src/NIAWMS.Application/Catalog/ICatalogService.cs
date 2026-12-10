using NIAWMS.Application.Common.Pagination;
using NIAWMS.Domain.Catalog;

namespace NIAWMS.Application.Catalog;

public interface ICatalogService
{
    Task<CatalogLookups> LookupsAsync();
    Task<Page<ItemRow>> ItemsAsync(ItemSearch search);
    Task<ItemRow> ItemAsync(Guid id);
    Task<Page<AssetRow>> AssetsAsync(AssetSearch search);
    Task<AssetDetails> AssetAsync(Guid id);
    Task<Guid> ResolveTagAsync(string tag);
    Task<Guid> SaveMasterAsync(SaveMasterCommand command);
    Task<Guid> SaveItemAsync(SaveItemCommand command);
    Task<Guid> RegisterAssetAsync(RegisterAssetCommand command);
    Task EditAssetAsync(EditAssetCommand command);
    Task DeactivateAssetAsync(Guid id,byte[] version,string reason);
}

