using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Requests;
public interface IRequestStore : NIAWMS.Application.Organization.IPeopleDirectory
{
    Task<EquipmentRequest?> FindAsync(Guid id,RequestScope scope,bool forUpdate=false);
    Task<RequestDetails?> DetailsAsync(Guid id,RequestScope scope);
    Task<Page<RequestRow>> ListAsync(RequestSearch search,RequestScope scope);
    Task<Page<RequestAsset>> AssetsAsync(string? term,int page);
    Task<RequestAsset?> AssetAsync(Guid id);
    Task<bool> EligibleAssetAsync(Guid id,bool forUpdate=false);
    void Add(EquipmentRequest request);
    void Add(ApprovalDecision decision);
    void ExpectVersion(EquipmentRequest request,byte[] version);
}
