using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;

public interface IStockPostingService
{
    Task<PostedOperation> TransferAsync(Guid receipt,ActorContext actor,TransferStockCommand command);
    Task<OperationResult> OpenCountAsync(Guid receipt,ActorContext actor,OpenCountCommand command);
    Task<OperationResult> PostCountAsync(Guid receipt,ActorContext actor,InventoryCount facts,CountDecisionCommand command);
    Task<OperationResult> PostAdjustmentAsync(Guid receipt,ActorContext actor,AdjustmentProposal facts,AdjustmentDecisionCommand command);
    Task<PostedOperation> PostAsync(Guid receiptId,ActorContext actor,StockMovementType type,Guid itemId,Guid locationId,
        decimal quantity,DateOnly businessDate,string reference,string reason,Guid? employeeId,Guid? departmentId);
}

