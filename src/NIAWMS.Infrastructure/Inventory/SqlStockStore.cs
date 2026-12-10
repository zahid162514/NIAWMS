using NIAWMS.Application.Common.Pagination;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Inventory;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Inventory;
public sealed class SqlStockStore(NiawmsDbContext db):IStockStore
{
    public async Task<StockLookups> LookupsAsync()=>new(
        await StockReadQueries.ActiveQuantityItems(db).OrderBy(i => i.Code)
            .Select(i => new StockChoice(i.Id, i.Code, i.Name, i.UnitCode)).Take(500).ToListAsync(),
        await StockReadQueries.ActiveLocations(db).OrderBy(l => l.Code)
            .Select(l => new StockChoice(l.Id, l.Code, l.Name, null)).Take(500).ToListAsync(),
        await (from e in db.Employees.AsNoTracking() join d in db.Departments on e.DepartmentId equals d.Id where e.IsActive&&d.IsActive orderby e.EmployeeCode
            select new StockChoice(e.Id,e.EmployeeCode,e.DisplayName,null)).Take(500).ToListAsync(),
        await db.Departments.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.Code).Take(500).Select(x=>new StockChoice(x.Id,x.Code,x.Name,null)).ToListAsync(),false);
    public async Task<StockTarget?> TargetAsync(Guid itemId,Guid locationId)
    {
        var item=await StockReadQueries.ActiveQuantityItems(db).Where(i => i.Id == itemId)
            .Select(i => new StockChoice(i.Id, i.Code, i.Name, i.UnitCode)).SingleOrDefaultAsync();
        var location=await StockReadQueries.ActiveLocations(db).Where(l => l.Id == locationId)
            .Select(l => new StockChoice(l.Id, l.Code, l.Name, null)).SingleOrDefaultAsync();
        if(item is null||location is null)return null;
        return new(item,location,await db.StockBalances.Where(x=>x.CatalogItemId==itemId&&x.StorageLocationId==locationId).Select(x=>(decimal?)x.Quantity).SingleOrDefaultAsync()??0m);
    }
    public async Task<Page<StockRow>> BalancesAsync(StockSearch search)
    {
        var query=StockReadQueries.Balances(db,search);
        var total=await query.CountAsync();
        return new(await query.ReadPage(search.Page).ToListAsync(),total,search.Page);
    }
    public async Task<Page<MovementRow>> MovementsAsync(MovementSearch search)
    {
        var query=StockReadQueries.Movements(db,search);
        var total=await query.CountAsync();
        return new(await query.ReadPage(search.Page).ToListAsync(),total,search.Page);
    }
    public async Task<MovementDetails?> MovementAsync(Guid id)
    {
        var movement=await db.StockMovements.AsNoTracking().Include(x=>x.Lines).SingleOrDefaultAsync(x=>x.Id==id);
        if(movement is null)return null;
        var line=movement.Lines.OrderBy(x=>x.SignedQuantity).First();
        var item=await db.CatalogItems.AsNoTracking().SingleAsync(x=>x.Id==line.CatalogItemId);
        var location=await db.StorageLocations.AsNoTracking().SingleAsync(x=>x.Id==line.StorageLocationId);
        string? recipient=null;
        if(movement.RecipientEmployeeId is {} employeeId)recipient=await db.Employees.Where(x=>x.Id==employeeId).Select(x=>x.EmployeeCode+" · "+x.DisplayName).SingleAsync();
        else if(movement.RecipientDepartmentId is {} departmentId)recipient=await db.Departments.Where(x=>x.Id==departmentId).Select(x=>x.Code+" · "+x.Name).SingleAsync();
        var balance=await db.StockBalances.Where(x=>x.CatalogItemId==item.Id&&x.StorageLocationId==location.Id).Select(x=>x.Quantity).SingleAsync();
        var legs=new List<MovementLeg>();
        foreach(var leg in movement.Lines.OrderBy(x=>x.SignedQuantity))
        {
            var legLocation=await db.StorageLocations.Where(x=>x.Id==leg.StorageLocationId).Select(x=>x.Code+" · "+x.Name).SingleAsync();
            var legBalance=await db.StockBalances.Where(x=>x.CatalogItemId==leg.CatalogItemId&&x.StorageLocationId==leg.StorageLocationId).Select(x=>x.Quantity).SingleAsync();
            legs.Add(new(leg.CatalogItemId,leg.StorageLocationId,item.Code+" · "+item.Name,legLocation,leg.SignedQuantity,leg.UnitCode,leg.BalanceAfter,legBalance));
        }
        return new(movement,item.Code+" · "+item.Name,location.Code+" · "+location.Name,recipient,balance){Legs=legs};
    }
    public Task<bool> RecipientActiveAsync(Guid? employeeId,Guid? departmentId)=>employeeId is {} id
        ? db.Employees.AnyAsync(e=>e.Id==id&&e.IsActive&&db.Departments.Any(d=>d.Id==e.DepartmentId&&d.IsActive))
        : db.Departments.AnyAsync(d=>d.Id==departmentId&&d.IsActive);
    public Task<StockBalance?> BalanceAsync(Guid itemId,Guid locationId)=>db.StockBalances.SingleOrDefaultAsync(x=>x.CatalogItemId==itemId&&x.StorageLocationId==locationId);
    public void Add(StockBalance balance)=>db.StockBalances.Add(balance);
    public void Add(StockMovement movement)=>db.StockMovements.Add(movement);
    public Task FlushAsync()
    {
        if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Stock flush requires a transaction.");
        return db.SaveChangesAsync();
    }
    public void Touch(StockBalance balance,byte[] version,DateTimeOffset now)
    {
        balance.Touch(now);db.Entry(balance).Property(x=>x.RowVersion).OriginalValue=version;
        db.Entry(balance).Property(x=>x.UpdatedAtUtc).IsModified=true;
    }
}



