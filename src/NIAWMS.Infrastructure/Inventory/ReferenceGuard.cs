using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Inventory;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Inventory;
public sealed class ReferenceGuard(NiawmsDbContext db):IReferenceGuard
{
    public async Task GuardAsync(IEnumerable<Guid> categoryIds,IEnumerable<Guid> itemIds,IEnumerable<Guid> warehouseIds,IEnumerable<Guid> locationIds)
    {
        if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Reference guards require the caller's transaction.");
        // Global order shared with catalog mutations: category, item, warehouse, location; sorted distinct IDs.
        // No identifier interpolation: each query is fixed and every value is a SQL parameter.
        foreach(var id in categoryIds.Distinct().Order())_=await db.Categories.FromSqlInterpolated($"SELECT * FROM [Categories] WITH (UPDLOCK, HOLDLOCK) WHERE [Id]={id}").ToListAsync();
        foreach(var id in itemIds.Distinct().Order())_=await db.CatalogItems.FromSqlInterpolated($"SELECT * FROM [CatalogItems] WITH (UPDLOCK, HOLDLOCK) WHERE [Id]={id}").ToListAsync();
        foreach(var id in warehouseIds.Distinct().Order())_=await db.Warehouses.FromSqlInterpolated($"SELECT * FROM [Warehouses] WITH (UPDLOCK, HOLDLOCK) WHERE [Id]={id}").ToListAsync();
        foreach(var id in locationIds.Distinct().Order())_=await db.StorageLocations.FromSqlInterpolated($"SELECT * FROM [StorageLocations] WITH (UPDLOCK, HOLDLOCK) WHERE [Id]={id}").ToListAsync();
    }
}

