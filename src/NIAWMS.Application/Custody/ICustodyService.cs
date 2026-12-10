using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;

using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Custody;
public interface ICustodyService
{
    Task<Page<CustodyRow>> ListAsync(CustodySearch search);
    Task<Page<RequestRow>> ApprovedAsync(int page=1,Guid? assetId=null);
    Task<CustodyLookup> LookupAsync(string tag);
    Task<IssuePreparation> PrepareAsync(Guid requestId);
    Task<CustodyDetails> DetailsAsync(Guid id);
    Task<IReadOnlyList<LocationChoice>> LocationsAsync();
    Task<OperationResult> CheckoutAsync(CheckoutAssetCommand command);
    Task<OperationResult> ReturnAsync(ReturnAssetCommand command);
}
