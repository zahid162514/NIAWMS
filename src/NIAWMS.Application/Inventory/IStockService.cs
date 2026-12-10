using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;

public interface IStockService
{
    Task<Page<StockRow>> BalancesAsync(StockSearch search);
    Task<Page<MovementRow>> MovementsAsync(MovementSearch search);
    Task<MovementDetails> MovementAsync(Guid id);
    Task<StockLookups> LookupsAsync(bool forPosting=false);
    Task<StockTarget> TargetAsync(Guid itemId,Guid locationId);
    Task<PostedOperation> ReceiveAsync(ReceiveStockCommand command);
    Task<PostedOperation> IssueAsync(IssueStockCommand command);
}
