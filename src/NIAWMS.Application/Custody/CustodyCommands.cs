using NIAWMS.Application.Catalog;

using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Custody;
public sealed record CheckoutAssetCommand(Guid RequestId,Guid ScannedAssetId,AssetCondition ConditionOut,byte[] RequestVersion,byte[] AssetVersion,Guid OperationKey);
public sealed record ReturnAssetCommand(Guid CustodyId,Guid ScannedAssetId,Guid ReceivingLocationId,AssetCondition ConditionIn,string MissingComponents,
    InspectionOutcome Inspection,string InspectionNotes,bool PhysicalReceived,byte[] CustodyVersion,byte[] AssetVersion,byte[] RequestVersion,Guid OperationKey);
