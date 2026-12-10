using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;

using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Custody;
public sealed record CustodySearch(int Page=1,bool IncludeReturned=false,bool OverdueOnly=false);
public sealed record CustodyRow(Guid Id,string Asset,string Employee,string Department,DateTimeOffset DueUtc,DateTimeOffset OpenedUtc,DateTimeOffset? ClosedUtc,ServiceStatus ServiceStatus);
public sealed record AssetReferences(Guid ItemId,Guid CategoryId,Guid WarehouseId,Guid LocationId,TrackingType TrackingType,bool ItemActive,bool CategoryActive,bool WarehouseActive,bool LocationActive);
public sealed record LocationChoice(Guid Id,string Label);
public sealed record CustodyLookup(Guid AssetId,Guid? CustodyId,bool CanOperate);
public sealed record IssuePreparation(EquipmentRequest Request,Asset Asset,string Requester,string Department,IReadOnlyList<string> Blockers,Guid? ExistingCustodyId);
public sealed record CustodyDetails(AssetCustody Custody,Checkout Checkout,ReturnRecord? Return,string Asset,string Employee,string Department,ServiceStatus ServiceStatus,
    AssetCondition Condition,byte[] AssetVersion,byte[] RequestVersion,string? ReceivingLocation,Guid? FaultId,bool CanReturn);
