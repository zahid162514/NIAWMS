using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;

public sealed record ReceiveStockCommand(Guid ItemId,Guid LocationId,decimal Quantity,string Reference,DateOnly BusinessDate,Guid OperationKey);
public sealed record IssueStockCommand(Guid ItemId,Guid LocationId,decimal Quantity,Guid? RecipientEmployeeId,Guid? RecipientDepartmentId,string Reason,Guid OperationKey);
