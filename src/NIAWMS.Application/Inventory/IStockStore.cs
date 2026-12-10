using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;

public interface IStockStore
{
    Task<StockLookups> LookupsAsync();
    Task<StockTarget?> TargetAsync(Guid itemId,Guid locationId);
    Task<Page<StockRow>> BalancesAsync(StockSearch search);
    Task<Page<MovementRow>> MovementsAsync(MovementSearch search);
    Task<MovementDetails?> MovementAsync(Guid id);
    Task<bool> RecipientActiveAsync(Guid? employeeId,Guid? departmentId);
    Task<StockBalance?> BalanceAsync(Guid itemId,Guid locationId);
    Task FlushAsync();
    void Touch(StockBalance balance,byte[] version,DateTimeOffset now);
    void Add(StockBalance balance);
    void Add(StockMovement movement);
}
