using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Requests;
public sealed record SaveDraftCommand(Guid? Id,Guid AssetId,string Purpose,DateTimeOffset FromUtc,DateTimeOffset DueUtc,byte[] Version,Guid OperationKey);
public sealed record RequestActionCommand(Guid Id,byte[] Version,Guid OperationKey,string Reason="",bool Approve=false);
