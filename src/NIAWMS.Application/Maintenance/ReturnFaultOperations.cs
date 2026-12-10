using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Custody;

using NIAWMS.Application.Identity;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Maintenance;
// Stage only: caller owns asset locking, operation receipt, transaction, SaveChanges and commit.
public interface IMaintenanceOperations
{
    Task<bool> HasOpenFaultsAsync(Guid assetId);
    Task StageReturnFaultAsync(Asset asset,ReturnRecord record,ActorContext actor);
}
public interface IReturnFaultStore
{
    void RequireTransaction();
    Task<bool> HasOpenFaultsAsync(Guid assetId);
    void Add(MaintenanceTicket ticket);
    void Add(ServiceAction action);
}
public sealed class ReturnFaultOperations(IReturnFaultStore store,IAuditWriter audit,IClock clock):IMaintenanceOperations
{
    public Task<bool> HasOpenFaultsAsync(Guid assetId)=>store.HasOpenFaultsAsync(assetId);
    public Task StageReturnFaultAsync(Asset asset,ReturnRecord record,ActorContext actor)
    {
        store.RequireTransaction();
        if(!actor.Permissions.Contains(CustodyPermissions.Operate)||!actor.MfaSatisfied||actor.EmployeeId is null)throw new RuleException("Forbidden");
        if(!record.RequiresFault||record.AssetId!=asset.Id)throw new RuleException("InvalidFault");
        var ticket=new MaintenanceTicket(asset.Id,actor.UserId,record.InspectionNotes,record.Id,clock.UtcNow);
        store.Add(ticket);store.Add(new ServiceAction(ticket.Id,actor.UserId,record.Inspection,record.InspectionNotes,clock.UtcNow));
        asset.HoldForFault(clock.UtcNow);audit.Stage(actor.UserId,"ReturnFaultReported","MaintenanceTicket",ticket.Id,record.InspectionNotes);
        return Task.CompletedTask;
    }
}
