using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
namespace NIAWMS.Application.Maintenance;
public interface IMaintenanceService
{
    Task<Page<FaultRow>> ListAsync(FaultSearch search);
    Task<MaintenanceAsset> AssetAsync(Guid id);
    Task<FaultDetails> TicketAsync(Guid id);
    Task<OperationResult> ReportAsync(ReportFaultCommand command);
    Task<OperationResult> NoteAsync(FaultWorkCommand command);
    Task<OperationResult> InspectAsync(FaultWorkCommand command);
    Task<OperationResult> CloseAsync(FaultWorkCommand command);
    Task<OperationResult> ClearAsync(AssetServiceCommand command);
    Task<OperationResult> UnavailableAsync(AssetServiceCommand command);
    Task<OperationResult> LostAsync(AssetServiceCommand command);
    Task<OperationResult> RetireAsync(AssetServiceCommand command);
}
