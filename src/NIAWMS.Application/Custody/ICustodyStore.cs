using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;

using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Custody;
public interface ICustodyStore
{
    Task<Asset?> AssetAsync(Guid id,bool forUpdate=false);
    Task<AssetReferences?> ReferencesAsync(Guid assetId,Guid? receivingLocationId=null);
    Task<RequestPerson?> RequesterAsync(Guid employeeId);
    Task<bool> HasOpenCustodyAsync(Guid assetId);
    Task<Guid?> OpenCustodyIdAsync(Guid assetId,RequestScope scope);
    Task<AssetCustody?> FindAsync(Guid id,RequestScope scope,bool forUpdate=false);
    Task<Checkout?> CheckoutAsync(Guid id);
    Task<CustodyDetails?> DetailsAsync(Guid id,RequestScope scope);
    Task<Page<CustodyRow>> ListAsync(CustodySearch search,RequestScope scope,DateTimeOffset now);
    Task<Page<RequestRow>> ApprovedAsync(int page,Guid? assetId);
    Task<IReadOnlyList<LocationChoice>> LocationsAsync();
    void Add(Checkout checkout);
    void Add(AssetCustody custody);
    void Add(ReturnRecord record);
    void Touch(Asset asset,byte[] version);
    void ExpectVersion(AssetCustody custody,byte[] version);
}
