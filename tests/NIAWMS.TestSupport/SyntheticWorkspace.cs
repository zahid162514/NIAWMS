using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;

namespace NIAWMS.TestSupport;

// Test/demo adapter only. Its gate and counters are not evidence of SQL transactions/rowversion.
public sealed partial class SyntheticWorkspace : ICatalogStore,IUnitOfWork,IAuditWriter,IClock
{
    public Dictionary<Guid,Category> Categories {get;}=[];
    public Dictionary<Guid,Warehouse> Warehouses {get;}=[];
    public Dictionary<Guid,StorageLocation> Locations {get;}=[];
    public Dictionary<Guid,CatalogItem> Items {get;}=[];
    public Dictionary<Guid,Asset> Assets {get;}=[];
    public List<AuditEvent> Audit {get;}=[];
    private readonly SemaphoreSlim gate=new(1,1);
    private long sequence;
    public DateTimeOffset UtcNow=>DateTimeOffset.UtcNow;
    public SyntheticWorkspace()
    {
        var broadcast=new Category("BROADCAST","Broadcast equipment",UtcNow); Add(broadcast);
        var it=new Category("IT","IT equipment",UtcNow); Add(it);
        var supplies=new Category("SUPPLIES","Consumable supplies",UtcNow); Add(supplies);
        var warehouse=new Warehouse("MAIN","Main warehouse",UtcNow); Add(warehouse);
        var a=new StorageLocation(warehouse.Id,"A","Equipment room",UtcNow); Add(a);
        var b=new StorageLocation(warehouse.Id,"B","Supply cabinet",UtcNow); Add(b);
        var camera=new CatalogItem("CAMERA","Camera body",broadcast.Id,TrackingType.Serialized,"EA",UtcNow); Add(camera);
        var laptop=new CatalogItem("LAPTOP","Laptop",it.Id,TrackingType.Serialized,"EA",UtcNow); Add(laptop);
        var cables=new CatalogItem("HDMI","HDMI cables",supplies.Id,TrackingType.Quantity,"EA",UtcNow); Add(cables);
        Add(new Asset("CAM-001",camera.Id,camera.TrackingType,"SYNTH-CAMERA-001","Nagorik Demo","Field camera",a.Id,AssetCondition.Good,UtcNow));
        Add(new Asset("IT-001",laptop.Id,laptop.TrackingType,"SYNTH-LAPTOP-001","Nagorik Demo","Newsroom laptop",a.Id,AssetCondition.Good,UtcNow));
        // No opening quantity is fabricated. Day03 receipts create the first balance.
    }
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> work,CancellationToken cancellationToken=default)
    { await gate.WaitAsync(cancellationToken); try{return await work();} finally{gate.Release();} }
    public void Stage(Guid actorId,string action,string entityType,Guid entityId,string? reason=null)=>Audit.Add(new()
    {ActorId=actorId,Action=action,EntityType=entityType,EntityId=entityId,Reason=reason,AtUtc=UtcNow,CorrelationId="synthetic"});
    public Task<CatalogLookups> LookupsAsync()=>Task.FromResult(new CatalogLookups(
        Categories.Values.OrderBy(x=>x.Code).Select(x=>new NamedOption(x.Id,x.Code,x.Name,x.IsActive,Convert.ToBase64String(x.RowVersion))).ToArray(),
        Warehouses.Values.Select(x=>new NamedOption(x.Id,x.Code,x.Name,x.IsActive,Convert.ToBase64String(x.RowVersion))).ToArray(),
        Locations.Values.OrderBy(x=>x.Code).Select(x=>new LocationOption(x.Id,x.WarehouseId,x.Code,x.Name,x.IsActive,Convert.ToBase64String(x.RowVersion))).ToArray(),
        Items.Values.OrderBy(x=>x.Code).Select(ItemRow).ToArray(),false));
    private ItemRow ItemRow(CatalogItem i)=>new(i.Id,i.Code,i.Name,i.CategoryId,Categories[i.CategoryId].Name,i.TrackingType,i.UnitCode,i.IsActive,Convert.ToBase64String(i.RowVersion));
    public Task<Page<ItemRow>> ItemsAsync(ItemSearch search)
    {
        var query=Items.Values.Where(x=>(search.IncludeInactive||x.IsActive)
            &&(search.TrackingType is null||x.TrackingType==search.TrackingType)
            &&(string.IsNullOrEmpty(search.Term)||x.Code.Contains(search.Term,StringComparison.OrdinalIgnoreCase)||x.Name.Contains(search.Term,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x=>x.Code).ThenBy(x=>x.Id).ToArray();
        return Task.FromResult(new Page<ItemRow>(query.Skip((search.Page-1)*25).Take(25).Select(ItemRow).ToArray(),query.Length,search.Page));
    }
    public Task<Page<AssetRow>> AssetsAsync(AssetSearch search)
    {
        var query=Assets.Values.Where(x=>(search.IncludeArchived||x.IsActive)&&(search.ItemId is null||x.CatalogItemId==search.ItemId)
            &&(string.IsNullOrEmpty(search.Term)||x.AssetTag.Contains(search.Term,StringComparison.OrdinalIgnoreCase)
                ||x.Make.Contains(search.Term,StringComparison.OrdinalIgnoreCase)||x.Model.Contains(search.Term,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x=>x.AssetTag).ThenBy(x=>x.Id).ToArray();
        return Task.FromResult(new Page<AssetRow>(query.Skip((search.Page-1)*25).Take(25).Select(x=>new AssetRow(x.Id,x.AssetTag,Items[x.CatalogItemId].Name,x.Make,x.Model,x.IsActive,x.ServiceStatus)).ToArray(),query.Length,search.Page));
    }
    public Task<CatalogItem?> ItemAsync(Guid id)=>Task.FromResult(Items.GetValueOrDefault(id));
    public Task<Asset?> AssetAsync(Guid id)=>Task.FromResult(Assets.GetValueOrDefault(id));
    public Task<Category?> CategoryAsync(Guid id)=>Task.FromResult(Categories.GetValueOrDefault(id));
    public Task<Warehouse?> WarehouseAsync(Guid id)=>Task.FromResult(Warehouses.GetValueOrDefault(id));
    public Task<StorageLocation?> LocationAsync(Guid id)=>Task.FromResult(Locations.GetValueOrDefault(id));
    public Task<Asset?> AssetByTagAsync(string tag)=>Task.FromResult(Assets.Values.SingleOrDefault(x=>x.AssetTag==tag));
    public Task<AssetUse> UseAsync(Guid assetId,Guid? employeeId,bool readAll,bool readDepartment)
    {
        var departmentId=Employees.Where(e=>e.Id==employeeId&&e.IsActive&&Departments.Any(d=>d.Id==e.DepartmentId&&d.IsActive)).Select(e=>(Guid?)e.DepartmentId).SingleOrDefault();
        var open=Custodies.Values.SingleOrDefault(c=>c.AssetId==assetId&&c.ClosedAtUtc is null);
        var visible=open is not null&&(readAll||open.EmployeeId==employeeId||(readDepartment&&open.DepartmentIdAtIssue==departmentId));
        var item=Items[Assets[assetId].CatalogItemId];
        return Task.FromResult(new AssetUse(open is not null,Tickets.Values.Any(t=>t.AssetId==assetId&&t.State!=NIAWMS.Domain.Maintenance.TicketState.Closed),item.IsActive&&Categories[item.CategoryId].IsActive&&item.TrackingType==TrackingType.Serialized,
            visible?open!.Id:null,visible?Employees.Single(e=>e.Id==open!.EmployeeId).DisplayName:null,visible?Checkouts[open!.CheckoutId].DueAtUtc:null));
    }
    public Task<bool> CodeExistsAsync(MasterKind kind,string code,Guid? excluding,Guid? warehouseId)=>Task.FromResult(kind switch
    {MasterKind.Category=>Categories.Values.Any(x=>x.Code==code&&x.Id!=excluding),MasterKind.Warehouse=>Warehouses.Values.Any(x=>x.Code==code&&x.Id!=excluding),_=>Locations.Values.Any(x=>x.Code==code&&x.Id!=excluding&&x.WarehouseId==warehouseId)});
    public Task<bool> ItemCodeExistsAsync(string code,Guid? excluding)=>Task.FromResult(Items.Values.Any(x=>x.Code==code&&x.Id!=excluding));
    public Task<bool> ItemHasReferencesAsync(Guid id)=>Task.FromResult(Assets.Values.Any(x=>x.CatalogItemId==id)
        || Balances.Values.Any(x=>x.CatalogItemId==id) || Movements.Values.Any(x=>x.Lines.Any(l=>l.CatalogItemId==id))
        || Counts.Values.Any(x=>x.CatalogItemId==id) || Proposals.Values.Any(x=>x.CatalogItemId==id));
    public Task<bool> CategoryHasActiveItemsAsync(Guid id)=>Task.FromResult(Items.Values.Any(x=>x.CategoryId==id&&x.IsActive));
    public Task<bool> WarehouseHasLocationsAsync(Guid id)=>Task.FromResult(Locations.Values.Any(x=>x.WarehouseId==id));
    public Task<bool> LocationHasActiveAssetsAsync(Guid id)=>Task.FromResult(Assets.Values.Any(x=>x.LastStorageLocationId==id&&x.IsActive));
    public Task<bool> LocationHasStockAsync(Guid id)=>Task.FromResult(Balances.Values.Any(x=>x.StorageLocationId==id&&x.Quantity>0));
    public Task<int> WarehouseCountAsync()=>Task.FromResult(Warehouses.Count);
    public Task<IReadOnlyList<AssetHistory>> HistoryAsync(Guid id)=>Task.FromResult<IReadOnlyList<AssetHistory>>(Audit.Where(x=>x.EntityType=="Asset"&&x.EntityId==id).OrderByDescending(x=>x.AtUtc).Take(50).Select(x=>new AssetHistory(x.AtUtc,x.Action,x.Reason)).ToArray());
    public Task GuardAsync(IEnumerable<Guid> categoryIds,IEnumerable<Guid> itemIds,IEnumerable<Guid> warehouseIds,IEnumerable<Guid> locationIds)=>Task.CompletedTask;
    public void Add(Category value){value.RowVersion=Next();Categories.Add(value.Id,value);}
    public void Add(Warehouse value){value.RowVersion=Next();Warehouses.Add(value.Id,value);}
    public void Add(StorageLocation value){value.RowVersion=Next();Locations.Add(value.Id,value);}
    public void Add(CatalogItem value){value.RowVersion=Next();Items.Add(value.Id,value);}
    public void Add(Asset value){value.RowVersion=Next();Assets.Add(value.Id,value);}
    private byte[] Next()=>BitConverter.GetBytes(Interlocked.Increment(ref sequence));
    public void ExpectVersion(CatalogMaster entity,byte[] version){CatalogRules.RequireVersion(entity.RowVersion,version);entity.RowVersion=Next();}
    public void ExpectVersion(Asset entity,byte[] version){CatalogRules.RequireVersion(entity.RowVersion,version);entity.RowVersion=Next();}
}

public sealed class FixedActor(string role) : ICurrentActor
{
    public static ActorContext ForRole(string role)
    {
        var employee=SyntheticPeople.ForRole(role);
        var permissions=CatalogPermissions.ForRoles([role]);
        permissions.UnionWith(NIAWMS.Application.Reporting.ReportPermissions.ForRoles([role]));
        if(role==Roles.Administrator)permissions.Add("Accounts.Manage");
        permissions.UnionWith(NIAWMS.Application.Inventory.StockPermissions.ForRoles([role]));
        permissions.UnionWith(NIAWMS.Application.Requests.RequestPermissions.ForRoles([role]));
        permissions.UnionWith(NIAWMS.Application.Custody.CustodyPermissions.ForRoles([role]));
            permissions.UnionWith(NIAWMS.Application.Maintenance.MaintenancePermissions.ForRoles([role]));
        return new(employee.UserId!.Value,role==Roles.Administrator?null:employee.Id,employee.DepartmentId,permissions,Roles.Privileged.Contains(role));
    }
    public ActorContext Actor {get;set;}=ForRole(role);
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default)=>Task.FromResult(Actor);
}
public sealed class HttpSyntheticActor(IHttpContextAccessor http):ICurrentActor
{
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default)
    {
        if(http.HttpContext?.User.Identity?.IsAuthenticated!=true) throw new RuleException("Forbidden");
        return Task.FromResult(FixedActor.ForRole(http.HttpContext.User.FindFirstValue(ClaimTypes.Role)??""));
    }
}
public sealed class SyntheticAccountState(IHttpContextAccessor http):IAccountService
{
    public Task<SessionState> StateAsync()=>Task.FromResult(new SessionState(false,false,false,"Synthetic "+http.HttpContext?.User.FindFirstValue(ClaimTypes.Role)));
    private static RuleException Denied()=>new("Forbidden");
    public Task<SignInOutcome> LoginAsync(string userName,string password)=>throw Denied();
    public Task<bool> VerifyMfaAsync(string code,string? recoveryCode=null)=>throw Denied();
    public Task LogoutAsync()=>throw Denied();
    public Task ChangePasswordAsync(string currentPassword,string newPassword)=>throw Denied();
    public Task ResetPasswordAsync(string userName,string token,string newPassword)=>throw Denied();
    public Task<MfaSetup> BeginMfaAsync()=>throw Denied();
    public Task<string[]> ConfirmMfaAsync(string code)=>throw Denied();
}
