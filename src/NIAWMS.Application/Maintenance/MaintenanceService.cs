using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Maintenance;
public sealed class MaintenanceService(IMaintenanceStore store,IReturnFaultStore faults,ICustodyStore custody,NIAWMS.Application.Organization.IPeopleDirectory people,ICatalogStore catalog,
    IIdempotentExecutor executor,ICurrentActor current,IAuditWriter audit,IClock clock):IMaintenanceService
{
    private async Task<(ActorContext Actor,MaintenanceScope Scope)> Context(string? permission=null)
    {
        var a=await current.RequireAsync();if(!a.Permissions.Contains(MaintenancePermissions.Read)||(permission is not null&&(!a.Permissions.Contains(permission)
            ||((a.Permissions.Contains(MaintenancePermissions.Mfa)||permission!=MaintenancePermissions.Report)&&!a.MfaSatisfied))))throw new RuleException("Forbidden");
        var p=await people.PersonAsync(a.UserId)??throw new RuleException("ActiveEmployeeRequired");if(p.Id!=a.EmployeeId)throw new RuleException("Forbidden");
        return(a,new(a.UserId,p.Id,p.DepartmentId,a.Permissions.Contains(MaintenancePermissions.All),a.Permissions.Contains(MaintenancePermissions.Department)));
    }
    private static RequestScope CustodyScope(MaintenanceScope s)=>new(s.EmployeeId,s.DepartmentId,s.All,s.Department);
    private static MaintenanceScope ReportScope(ActorContext actor,MaintenanceScope scope)=>scope with{All=actor.Permissions.Contains(MaintenancePermissions.Work)};
    private static string V(byte[] version)=>Convert.ToBase64String(version);
    private static OperationRequest Operation(ActorContext a,string name,Guid key,params string?[] fields)
    => StockPayload.CreateRequest(a, "Maintenance." + name + ".v1", key, fields);
    private async Task<Asset> LoadAsset(Guid id,MaintenanceScope scope,bool write=false,byte[]? version=null)
    {
        if(!scope.All&&!await store.CanReadAssetAsync(id,scope))throw new RuleException("NotFound");
        var asset=await custody.AssetAsync(id,write)??throw new RuleException("NotFound");
        if(write){CatalogRules.RequireVersion(asset.RowVersion,version!);if(!asset.IsActive)throw new RuleException("AssetArchived");}
        return asset;
    }
    public async Task<Page<FaultRow>> ListAsync(FaultSearch s)
    {var(_,scope)=await Context();return await store.ListAsync(s with{Page=Math.Clamp(s.Page,1,10000)},scope);}
    private async Task<MaintenanceAsset> AssetData(Guid id,ActorContext actor,MaintenanceScope scope)
    {
        var asset=await LoadAsset(id,scope);var item=await catalog.ItemAsync(asset.CatalogItemId)??throw new RuleException("NotFound");
        var open=await custody.OpenCustodyIdAsync(id,CustodyScope(scope));string? holder=null;
        if(open is {} cid)holder=(await custody.DetailsAsync(cid,CustodyScope(scope)))?.Employee;
        var write=!actor.Permissions.Contains(MaintenancePermissions.Mfa)||actor.MfaSatisfied;
        var canReport=asset.IsActive&&write&&actor.Permissions.Contains(MaintenancePermissions.Report)
            &&(actor.Permissions.Contains(MaintenancePermissions.Work)||await custody.OpenCustodyIdAsync(id,CustodyScope(ReportScope(actor,scope))) is not null);
        return new(asset,item.Name,open,holder,await store.OpenCountAsync(id,scope),canReport,
            asset.IsActive&&actor.MfaSatisfied&&actor.Permissions.Contains(MaintenancePermissions.Work),asset.IsActive&&actor.MfaSatisfied&&actor.Permissions.Contains(MaintenancePermissions.Manage),
            scope.All?await store.ActionsAsync(null,id):[]);
    }
    public async Task<MaintenanceAsset> AssetAsync(Guid id){var(a,s)=await Context();return await AssetData(id,a,s);}
    public async Task<FaultDetails> TicketAsync(Guid id)
    {var(a,s)=await Context();var t=await store.FindAsync(id,s)??throw new RuleException("NotFound");return new(t,await AssetData(t.AssetId,a,s),await store.ActionsAsync(id,null));}
    public async Task<OperationResult> ReportAsync(ReportFaultCommand c)
    {
        var(a,s)=await Context(MaintenancePermissions.Report);await LoadAsset(c.AssetId,ReportScope(a,s));var description=CatalogRules.Text(c.Description,500);
        return await executor.ExecuteResultAsync(Operation(a,"Report",c.OperationKey,c.AssetId.ToString("D"),description,V(c.AssetVersion)),async _=>{
            var(fresh,currentScope)=await Context(MaintenancePermissions.Report);var scope=ReportScope(fresh,currentScope);var asset=await LoadAsset(c.AssetId,scope,true,c.AssetVersion);
            var open=await custody.OpenCustodyIdAsync(asset.Id,CustodyScope(scope));if(!scope.All&&open is null)throw new RuleException("NotFound");
            var ticket=new MaintenanceTicket(asset.Id,fresh.UserId,description,null,clock.UtcNow,open);faults.Add(ticket);
            faults.Add(ServiceAction.ForTicket(ticket.Id,fresh.UserId,ServiceActionKind.FaultReported,null,description,clock.UtcNow));
            asset.HoldForFault(clock.UtcNow);custody.Touch(asset,c.AssetVersion);audit.Stage(fresh.UserId,"FaultReported","MaintenanceTicket",ticket.Id,description);
            audit.Stage(fresh.UserId,"AssetHeldForFault","Asset",asset.Id);return new(ticket.Id,null,"MaintenanceTicket");
        });
    }
    public Task<OperationResult> NoteAsync(FaultWorkCommand c)=>Work(c,"Note");
    public Task<OperationResult> InspectAsync(FaultWorkCommand c)=>Work(c,"Inspect");
    public Task<OperationResult> CloseAsync(FaultWorkCommand c)=>Work(c,"Close");
    private async Task<OperationResult> Work(FaultWorkCommand c,string action)
    {
        var permission=action=="Close"?MaintenancePermissions.Manage:MaintenancePermissions.Work;
        var(a,s)=await Context(permission);var facts=await store.FindAsync(c.TicketId,s)??throw new RuleException("NotFound");var notes=CatalogRules.Text(c.Notes,500);
        return await executor.ExecuteResultAsync(Operation(a,action,c.OperationKey,c.TicketId.ToString("D"),notes,c.Outcome?.ToString(),V(c.TicketVersion),V(c.AssetVersion)),async _=>{
            var(fresh,scope)=await Context(permission);var asset=await LoadAsset(facts.AssetId,scope,true,c.AssetVersion);
            var ticket=await store.FindAsync(c.TicketId,scope,true)??throw new RuleException("NotFound");CatalogRules.RequireVersion(ticket.RowVersion,c.TicketVersion);
            ServiceActionKind kind;InspectionOutcome? outcome=null;
            if(action=="Note"){ticket.Note(clock.UtcNow);kind=ServiceActionKind.Note;}
            else if(action=="Inspect"){outcome=c.Outcome??throw new RuleException("InspectionRequired");ticket.Inspect(outcome.Value,clock.UtcNow);kind=ServiceActionKind.Inspection;}
            else {ticket.Close(fresh.UserId,clock.UtcNow);kind=ServiceActionKind.FaultClosed;outcome=InspectionOutcome.Passed;}
            store.ExpectVersion(ticket,c.TicketVersion);faults.Add(ServiceAction.ForTicket(ticket.Id,fresh.UserId,kind,outcome,notes,clock.UtcNow));
            asset.HoldForFault(clock.UtcNow);custody.Touch(asset,c.AssetVersion);audit.Stage(fresh.UserId,"Maintenance"+action,"MaintenanceTicket",ticket.Id,notes);
            return new(ticket.Id,null,"MaintenanceTicket");
        });
    }
    public Task<OperationResult> ClearAsync(AssetServiceCommand c)=>ChangeAsset(c,"Clear");
    public Task<OperationResult> UnavailableAsync(AssetServiceCommand c)=>ChangeAsset(c,"Unavailable");
    public Task<OperationResult> LostAsync(AssetServiceCommand c)=>ChangeAsset(c,"Lost");
    public Task<OperationResult> RetireAsync(AssetServiceCommand c)=>ChangeAsset(c,"Retire");
    private async Task<OperationResult> ChangeAsset(AssetServiceCommand c,string action)
    {
        var(a,s)=await Context(MaintenancePermissions.Manage);await LoadAsset(c.AssetId,s);var notes=CatalogRules.Text(c.Notes,500);
        return await executor.ExecuteResultAsync(Operation(a,action,c.OperationKey,c.AssetId.ToString("D"),notes,c.Inspection?.ToString(),c.Condition?.ToString(),V(c.AssetVersion)),async _=>{
            var(fresh,scope)=await Context(MaintenancePermissions.Manage);var asset=await LoadAsset(c.AssetId,scope,true,c.AssetVersion);ServiceActionKind kind;
            if(action=="Clear")
            {
                asset.ClearForService(await custody.HasOpenCustodyAsync(asset.Id),await faults.HasOpenFaultsAsync(asset.Id),c.Inspection==InspectionOutcome.Passed,c.Condition??throw new RuleException("InspectionRequired"),clock.UtcNow);kind=ServiceActionKind.Cleared;
            }
            else if(action=="Unavailable"){asset.SetUnavailable(clock.UtcNow);kind=ServiceActionKind.Unavailable;}
            else if(action=="Lost"){asset.MarkLost(clock.UtcNow);kind=ServiceActionKind.Lost;}
            else {asset.Retire(clock.UtcNow);kind=ServiceActionKind.Retired;}
            custody.Touch(asset,c.AssetVersion);faults.Add(ServiceAction.ForAsset(asset.Id,fresh.UserId,kind,notes,clock.UtcNow,c.Condition));audit.Stage(fresh.UserId,"Service"+action,"Asset",asset.Id,notes);
            return new(asset.Id,null,"MaintenanceAsset");
        });
    }
}
