using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Requests;
public interface IRequestService
{
    Task<Page<RequestRow>> ListAsync(RequestSearch search);
    Task<Page<RequestAsset>> AssetsAsync(string? term,int page=1);
    Task<RequestAsset> AssetAsync(Guid id);
    Task<RequestDetails> DetailsAsync(Guid id);
    Task<OperationResult> SaveAsync(SaveDraftCommand command);
    Task<OperationResult> SubmitAsync(RequestActionCommand command);
    Task<OperationResult> DecideAsync(RequestActionCommand command);
    Task<OperationResult> CancelAsync(RequestActionCommand command);
}
