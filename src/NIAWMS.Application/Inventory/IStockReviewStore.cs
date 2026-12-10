using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;
public interface IStockReviewStore
{
    Task<InventoryCount?> CountAsync(Guid id,bool forUpdate=false);
    Task<AdjustmentProposal?> AdjustmentAsync(Guid id,bool forUpdate=false);
    Task<Page<CountRow>> CountsAsync(ReviewSearch search,Guid actor);
    Task<Page<AdjustmentRow>> AdjustmentsAsync(ReviewSearch search,Guid actor);
    Task<CountDetails?> CountDetailsAsync(Guid id);
    Task<AdjustmentDetails?> AdjustmentDetailsAsync(Guid id);
    void Add(InventoryCount count);
    void Add(AdjustmentProposal proposal);
    void ExpectVersion(InventoryCount count,byte[] version);
    void ExpectVersion(AdjustmentProposal proposal,byte[] version);
}
