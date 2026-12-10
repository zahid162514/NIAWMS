using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;
public interface IStockReviewService
{
    Task<Page<CountRow>> CountsAsync(ReviewSearch search);
    Task<Page<AdjustmentRow>> AdjustmentsAsync(ReviewSearch search);
    Task<CountDetails> CountAsync(Guid id);
    Task<AdjustmentDetails> AdjustmentAsync(Guid id);
    Task<PostedOperation> TransferAsync(TransferStockCommand command);
    Task<OperationResult> OpenCountAsync(OpenCountCommand command);
    Task<OperationResult> SubmitCountAsync(SubmitCountCommand command);
    Task<OperationResult> CancelCountAsync(CancelCountCommand command);
    Task<OperationResult> DecideCountAsync(CountDecisionCommand command);
    Task<OperationResult> SubmitAdjustmentAsync(SubmitAdjustmentCommand command);
    Task<OperationResult> DecideAdjustmentAsync(AdjustmentDecisionCommand command);
}
