using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Inventory;
internal static class StockReadQueries
{
    internal static IQueryable<CatalogItem> ActiveQuantityItems(NiawmsDbContext db) =>
        from i in db.CatalogItems.AsNoTracking()
        join c in db.Categories on i.CategoryId equals c.Id
        where i.IsActive && c.IsActive && i.TrackingType == TrackingType.Quantity
        select i;

    internal static IQueryable<StorageLocation> ActiveLocations(NiawmsDbContext db) =>
        from l in db.StorageLocations.AsNoTracking()
        join w in db.Warehouses on l.WarehouseId equals w.Id
        where l.IsActive && w.IsActive
        select l;

    // Sort/filter SQL entities before constructing positional records. Keep paging after projection.
    internal static IQueryable<StockRow> Balances(NiawmsDbContext db,StockSearch search)=>
        from b in db.StockBalances.AsNoTracking()
        join i in db.CatalogItems on b.CatalogItemId equals i.Id
        join l in db.StorageLocations on b.StorageLocationId equals l.Id
        where (search.LocationId==null||l.Id==search.LocationId)&&(!search.HideZero||b.Quantity!=0)
            &&(search.Term==null||search.Term==""||i.Code.Contains(search.Term)||i.Name.Contains(search.Term))
        orderby i.Code,l.Code,i.Id,l.Id
        select new StockRow(i.Id,i.Code,i.Name,l.Id,l.Code,l.Name,b.Quantity,i.UnitCode);
    internal static IQueryable<MovementRow> Movements(NiawmsDbContext db,MovementSearch search)=>
        from l in db.StockMovementLines.AsNoTracking()
        join m in db.StockMovements on l.MovementId equals m.Id
        join i in db.CatalogItems on l.CatalogItemId equals i.Id
        join s in db.StorageLocations on l.StorageLocationId equals s.Id
        where (search.ItemId==null||i.Id==search.ItemId)&&(search.LocationId==null||s.Id==search.LocationId)
        orderby m.PostedAtUtc descending,m.Id descending,l.Id
        select new MovementRow(m.Id,m.Reference,m.Type,m.PostedAtUtc,i.Code+" · "+i.Name,s.Code+" · "+s.Name,l.SignedQuantity,l.UnitCode);
}
