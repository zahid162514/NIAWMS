using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;
public sealed record TransferStockCommand(Guid ItemId,Guid FromId,Guid ToId,decimal Quantity,string Reason,Guid? RelatedMovementId,Guid OperationKey);
public sealed record OpenCountCommand(Guid ItemId,Guid LocationId,Guid OperationKey);
public sealed record SubmitCountCommand(Guid Id,decimal CountedQuantity,string Reason,byte[] Version,Guid OperationKey);
public sealed record CountDecisionCommand(Guid Id,byte[] Version,bool Approve,string Reason,Guid OperationKey);
public sealed record CancelCountCommand(Guid Id,byte[] Version,string Reason,Guid OperationKey);
public sealed record SubmitAdjustmentCommand(Guid ItemId,Guid LocationId,decimal Delta,string Reason,Guid? RelatedMovementId,Guid OperationKey);
public sealed record AdjustmentDecisionCommand(Guid Id,byte[] Version,bool Approve,string Reason,Guid OperationKey);
