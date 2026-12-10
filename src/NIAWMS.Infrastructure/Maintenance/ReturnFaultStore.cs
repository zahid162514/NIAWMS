using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Maintenance;
public sealed class ReturnFaultStore(NiawmsDbContext db):IReturnFaultStore
{
    public void RequireTransaction(){if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Fault staging requires the caller's transaction.");}
    public Task<bool> HasOpenFaultsAsync(Guid assetId)=>db.MaintenanceTickets.AnyAsync(t=>t.AssetId==assetId&&t.State!=TicketState.Closed);
    public void Add(MaintenanceTicket ticket){RequireTransaction();db.MaintenanceTickets.Add(ticket);}
    public void Add(ServiceAction action){RequireTransaction();db.ServiceActions.Add(action);}
}
