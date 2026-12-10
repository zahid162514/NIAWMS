using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
namespace NIAWMS.Application.Maintenance;
public sealed record ReportFaultCommand(Guid AssetId,string Description,byte[] AssetVersion,Guid OperationKey);
public sealed record FaultWorkCommand(Guid TicketId,string Notes,InspectionOutcome? Outcome,byte[] TicketVersion,byte[] AssetVersion,Guid OperationKey);
public sealed record AssetServiceCommand(Guid AssetId,string Notes,byte[] AssetVersion,Guid OperationKey,InspectionOutcome? Inspection=null,AssetCondition? Condition=null);
