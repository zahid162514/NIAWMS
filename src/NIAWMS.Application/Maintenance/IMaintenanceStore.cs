using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
namespace NIAWMS.Application.Maintenance;
public interface IMaintenanceStore
{
    Task<bool> CanReadAssetAsync(Guid assetId,MaintenanceScope scope);
    Task<MaintenanceTicket?> FindAsync(Guid id,MaintenanceScope scope,bool forUpdate=false);
    Task<Page<FaultRow>> ListAsync(FaultSearch search,MaintenanceScope scope);
    Task<IReadOnlyList<ServiceAction>> ActionsAsync(Guid? ticketId,Guid? assetId);
    Task<int> OpenCountAsync(Guid assetId,MaintenanceScope scope);
    void ExpectVersion(MaintenanceTicket ticket,byte[] version);
}
