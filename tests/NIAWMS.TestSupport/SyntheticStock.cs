using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;

namespace NIAWMS.TestSupport;

public sealed partial class SyntheticWorkspace:IStockStore,IIdempotentExecutor,IReferenceGuard
{
    public Dictionary<(Guid Item,Guid Location),StockBalance> Balances {get;}=[];
    public Dictionary<Guid,StockMovement> Movements {get;}=[];
    public Dictionary<(Guid Actor,string Operation,Guid Key),(string Hash,OperationResult Result)> Receipts {get;}=[];
    public List<Employee> Employees {get;}=NIAWMS.Application.Identity.Roles.All.Select(SyntheticPeople.ForRole).ToList();
    public List<Department> Departments {get;}=SyntheticPeople.Departments.ToList();
    public bool FailBeforeCompletion {get;set;}
    public bool FailAfterTouch {get;set;}
    private static T Copy<T>(T value) where T:class => (T)typeof(object).GetMethod("MemberwiseClone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(value,null)!;
    async Task<PostedOperation> IIdempotentExecutor.ExecuteAsync(OperationRequest request,Func<Guid,Task<PostedOperation>> work)
    {
        var result=await ((IIdempotentExecutor)this).ExecuteResultAsync(request,async id=>{var p=await work(id);return new(p.MovementId,p.NewBalance,"Movement");});
        if(result.Kind!="Movement"||result.Balance is null)throw new RuleException("IdempotencyConflict");
        return new(result.Id,result.Balance.Value);
    }
    async Task<OperationResult> IIdempotentExecutor.ExecuteResultAsync(OperationRequest request,Func<Guid,Task<OperationResult>> work)
    {
        return await ExecuteAsync(async()=>{
            var key=(request.ActorId,request.Name,request.Key);
            if(Receipts.TryGetValue(key,out var existing))
            {
                if(existing.Hash!=request.Hash)throw new RuleException("IdempotencyConflict");
                return existing.Result;
            }
            // Fixture-only mementos preserve identities/opaque version bytes; not SQL transaction proof.
            var assets=Assets.ToDictionary(x=>x.Key,x=>Copy(x.Value));var custodies=Custodies.ToDictionary(x=>x.Key,x=>Copy(x.Value));
            var checkoutIds=Checkouts.Keys.ToHashSet();var returnIds=Returns.Keys.ToHashSet();var tickets=Tickets.ToDictionary(x=>x.Key,x=>Copy(x.Value));var actionIds=ServiceActions.Keys.ToHashSet();
            var saved=Balances.ToDictionary(x=>x.Key,x=>Copy(x.Value));
            var counts=Counts.ToDictionary(x=>x.Key,x=>Copy(x.Value));
            var proposals=Proposals.ToDictionary(x=>x.Key,x=>Copy(x.Value));
            var requests=Requests.ToDictionary(x=>x.Key,x=>Copy(x.Value));var decisions=Decisions.Keys.ToHashSet();
            var movementIds=Movements.Keys.ToHashSet();var auditCount=Audit.Count;var importKeys=ImportRows.Keys.ToHashSet();
            try
            {
                var result=await work(Guid.NewGuid());
                if(FailBeforeCompletion)throw new IOException("Synthetic failure before operation completion");
                Receipts.Add(key,(request.Hash,result));return result;
            }
            catch
            {
                Assets.Clear();foreach(var(pair,value)in assets)Assets.Add(pair,value);
                Custodies.Clear();foreach(var(pair,value)in custodies)Custodies.Add(pair,value);
                foreach(var id in Checkouts.Keys.Where(x=>!checkoutIds.Contains(x)).ToArray())Checkouts.Remove(id);
                foreach(var id in Returns.Keys.Where(x=>!returnIds.Contains(x)).ToArray())Returns.Remove(id);
                Tickets.Clear();foreach(var(pair,value)in tickets)Tickets.Add(pair,value);
                foreach(var id in ServiceActions.Keys.Where(x=>!actionIds.Contains(x)).ToArray())ServiceActions.Remove(id);
                Requests.Clear();foreach(var(pair,value)in requests)Requests.Add(pair,value);
                foreach(var id in Decisions.Keys.Where(x=>!decisions.Contains(x)).ToArray())Decisions.Remove(id);
                Balances.Clear();foreach(var(pair,value)in saved)Balances.Add(pair,value);
                Counts.Clear();foreach(var(pair,value)in counts)Counts.Add(pair,value);
                Proposals.Clear();foreach(var(pair,value)in proposals)Proposals.Add(pair,value);
                foreach(var id in Movements.Keys.Where(x=>!movementIds.Contains(x)).ToArray())Movements.Remove(id);
                foreach(var k in ImportRows.Keys.Where(k=>!importKeys.Contains(k)).ToArray())ImportRows.Remove(k);
                Audit.RemoveRange(auditCount,Audit.Count-auditCount);throw;
            }
        });
    }
    Task<StockLookups> IStockStore.LookupsAsync()=>Task.FromResult(new StockLookups(
        Items.Values.Where(i=>i.IsActive&&i.TrackingType==TrackingType.Quantity&&Categories[i.CategoryId].IsActive).OrderBy(i=>i.Code).Select(i=>new StockChoice(i.Id,i.Code,i.Name,i.UnitCode)).Take(500).ToArray(),
        Locations.Values.Where(l=>l.IsActive&&Warehouses[l.WarehouseId].IsActive).OrderBy(l=>l.Code).Select(l=>new StockChoice(l.Id,l.Code,l.Name)).Take(500).ToArray(),
        Employees.Where(e=>e.IsActive&&Departments.Any(d=>d.Id==e.DepartmentId&&d.IsActive)).Select(e=>new StockChoice(e.Id,e.EmployeeCode,e.DisplayName)).Take(500).ToArray(),
        Departments.Where(d=>d.IsActive).Select(d=>new StockChoice(d.Id,d.Code,d.Name)).Take(500).ToArray(),false));
    public Task<StockTarget?> TargetAsync(Guid itemId,Guid locationId)
    {
        var item=Items.GetValueOrDefault(itemId);var location=Locations.GetValueOrDefault(locationId);
        if(item is not {IsActive:true,TrackingType:TrackingType.Quantity}||!Categories[item.CategoryId].IsActive
            || location is not {IsActive:true}||!Warehouses[location.WarehouseId].IsActive)return Task.FromResult<StockTarget?>(null);
        return Task.FromResult<StockTarget?>(new(new(item.Id,item.Code,item.Name,item.UnitCode),new(location.Id,location.Code,location.Name),
            Balances.GetValueOrDefault((itemId,locationId))?.Quantity??0));
    }
    public Task<Page<StockRow>> BalancesAsync(StockSearch search)
    {
        var query=Balances.Values.Select(b=>new StockRow(b.CatalogItemId,Items[b.CatalogItemId].Code,Items[b.CatalogItemId].Name,
            b.StorageLocationId,Locations[b.StorageLocationId].Code,Locations[b.StorageLocationId].Name,b.Quantity,Items[b.CatalogItemId].UnitCode))
            .Where(x=>(search.LocationId is null||x.LocationId==search.LocationId)&&(!search.HideZero||x.Quantity!=0)
                &&(string.IsNullOrEmpty(search.Term)||x.ItemCode.Contains(search.Term,StringComparison.OrdinalIgnoreCase)||x.Item.Contains(search.Term,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x=>x.ItemCode).ThenBy(x=>x.LocationCode).ThenBy(x=>x.ItemId).ThenBy(x=>x.LocationId).ToArray();
        return Task.FromResult(new Page<StockRow>(query.Skip((search.Page-1)*25).Take(25).ToArray(),query.Length,search.Page));
    }
    public Task<Page<MovementRow>> MovementsAsync(MovementSearch search)
    {
        var rows=Movements.Values.SelectMany(m=>m.Lines.Where(l=>(search.ItemId is null||l.CatalogItemId==search.ItemId)&&(search.LocationId is null||l.StorageLocationId==search.LocationId))
            .Select(l=>new MovementRow(m.Id,m.Reference,m.Type,m.PostedAtUtc,Items[l.CatalogItemId].Code+" · "+Items[l.CatalogItemId].Name,
                Locations[l.StorageLocationId].Code+" · "+Locations[l.StorageLocationId].Name,l.SignedQuantity,l.UnitCode)))
            .OrderByDescending(x=>x.PostedAtUtc).ThenByDescending(x=>x.Id).ToArray();
        return Task.FromResult(new Page<MovementRow>(rows.Skip((search.Page-1)*25).Take(25).ToArray(),rows.Length,search.Page));
    }
    public Task<MovementDetails?> MovementAsync(Guid id)
    {
        if(!Movements.TryGetValue(id,out var movement))return Task.FromResult<MovementDetails?>(null);
        var line=movement.Lines.OrderBy(x=>x.SignedQuantity).First();
        var recipient=movement.RecipientEmployeeId is {} e?Employees.Single(x=>x.Id==e).DisplayName
            :movement.RecipientDepartmentId is {} d?Departments.Single(x=>x.Id==d).Name:null;
        return Task.FromResult<MovementDetails?>(new(movement,Items[line.CatalogItemId].Code+" · "+Items[line.CatalogItemId].Name,
            Locations[line.StorageLocationId].Code+" · "+Locations[line.StorageLocationId].Name,recipient,Balances[(line.CatalogItemId,line.StorageLocationId)].Quantity){Legs=movement.Lines.OrderBy(l=>l.SignedQuantity).Select(l=>new MovementLeg(l.CatalogItemId,l.StorageLocationId,Items[l.CatalogItemId].Code+" · "+Items[l.CatalogItemId].Name,Locations[l.StorageLocationId].Code+" · "+Locations[l.StorageLocationId].Name,l.SignedQuantity,l.UnitCode,l.BalanceAfter,Balances[(l.CatalogItemId,l.StorageLocationId)].Quantity)).ToArray()});
    }
    public Task<bool> RecipientActiveAsync(Guid? employeeId,Guid? departmentId)=>Task.FromResult(employeeId is {} id
        ?Employees.Any(e=>e.Id==id&&e.IsActive&&Departments.Any(d=>d.Id==e.DepartmentId&&d.IsActive))
        :Departments.Any(d=>d.Id==departmentId&&d.IsActive));
    public Task<StockBalance?> BalanceAsync(Guid itemId,Guid locationId)=>Task.FromResult(Balances.GetValueOrDefault((itemId,locationId)));
    public Task FlushAsync()=>Task.CompletedTask;
    public void Touch(StockBalance balance,byte[] version,DateTimeOffset now)
    {
        CatalogRules.RequireVersion(balance.RowVersion,version);balance.Touch(now);balance.RowVersion=Next();
        if(FailAfterTouch)throw new IOException("Synthetic failure between transfer legs");
    }
    public void Add(StockBalance balance){balance.RowVersion=Next();Balances.Add((balance.CatalogItemId,balance.StorageLocationId),balance);}
    public void Add(StockMovement movement)
    {
        Movements.Add(movement.Id,movement);
        foreach(var line in movement.Lines)Balances[(line.CatalogItemId,line.StorageLocationId)].RowVersion=Next();
    }
}


