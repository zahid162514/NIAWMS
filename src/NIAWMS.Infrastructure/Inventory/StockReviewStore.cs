using NIAWMS.Application.Common.Pagination;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Inventory;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Inventory;
public sealed class StockReviewStore(NiawmsDbContext db):IStockReviewStore
{
    public async Task<InventoryCount?> CountAsync(Guid id,bool forUpdate=false)
    {
        if(!forUpdate)return await db.InventoryCounts.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id);
        if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Count mutation requires a transaction.");
        return (await db.InventoryCounts.FromSqlInterpolated($"SELECT * FROM [InventoryCounts] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id}").ToListAsync()).SingleOrDefault();
    }
    public async Task<AdjustmentProposal?> AdjustmentAsync(Guid id,bool forUpdate=false)
    {
        if(!forUpdate)return await db.AdjustmentProposals.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id);
        if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Adjustment mutation requires a transaction.");
        return (await db.AdjustmentProposals.FromSqlInterpolated($"SELECT * FROM [AdjustmentProposals] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id}").ToListAsync()).SingleOrDefault();
    }
    internal static IQueryable<CountRow> Counts(NiawmsDbContext db,ReviewSearch s,Guid actor)=>
        from c in db.InventoryCounts.AsNoTracking() join i in db.CatalogItems on c.CatalogItemId equals i.Id
        join l in db.StorageLocations on c.StorageLocationId equals l.Id
        where (c.State!=ReviewState.Draft||c.CounterId==actor)&&(!s.Mine||c.CounterId==actor)&&(!s.PendingOnly||c.State==ReviewState.Submitted)
        orderby c.OpenedAtUtc descending,c.Id descending
        select new CountRow(c.Id,i.Code+" · "+i.Name,l.Code+" · "+l.Name,c.SnapshotQuantity,c.CountedQuantity,c.UnitCode,c.State,c.CounterId,c.OpenedAtUtc);
    internal static IQueryable<AdjustmentRow> Adjustments(NiawmsDbContext db,ReviewSearch s,Guid actor)=>
        from p in db.AdjustmentProposals.AsNoTracking() join i in db.CatalogItems on p.CatalogItemId equals i.Id
        join l in db.StorageLocations on p.StorageLocationId equals l.Id
        where (!s.Mine||p.ProposerId==actor)&&(!s.PendingOnly||p.State==ReviewState.Submitted)
        orderby p.SubmittedAtUtc descending,p.Id descending
        select new AdjustmentRow(p.Id,i.Code+" · "+i.Name,l.Code+" · "+l.Name,p.Delta,p.UnitCode,p.State,p.ProposerId,p.SubmittedAtUtc);
    public async Task<Page<CountRow>> CountsAsync(ReviewSearch search,Guid actor)
    {
        var q=Counts(db,search,actor);return new(await q.ReadPage(search.Page).ToListAsync(),await q.CountAsync(),search.Page);
    }
    public async Task<Page<AdjustmentRow>> AdjustmentsAsync(ReviewSearch search,Guid actor)
    {
        var q=Adjustments(db,search,actor);return new(await q.ReadPage(search.Page).ToListAsync(),await q.CountAsync(),search.Page);
    }
    public async Task<CountDetails?> CountDetailsAsync(Guid id)
    {
        var c=await CountAsync(id);if(c is null)return null;
        var item=await db.CatalogItems.Where(x=>x.Id==c.CatalogItemId).Select(x=>x.Code+" · "+x.Name).SingleAsync();
        var location=await db.StorageLocations.Where(x=>x.Id==c.StorageLocationId).Select(x=>x.Code+" · "+x.Name).SingleAsync();
        var balance=await db.StockBalances.AsNoTracking().SingleAsync(x=>x.CatalogItemId==c.CatalogItemId&&x.StorageLocationId==c.StorageLocationId);
        var movement=await db.StockMovements.Where(x=>x.CountId==id).Select(x=>(Guid?)x.Id).SingleOrDefaultAsync();
        return new(c,item,location,balance.Quantity,movement,false,false,false){IsStale=!balance.RowVersion.SequenceEqual(c.SnapshotRowVersion)};
    }
    public async Task<AdjustmentDetails?> AdjustmentDetailsAsync(Guid id)
    {
        var p=await AdjustmentAsync(id);if(p is null)return null;
        var item=await db.CatalogItems.Where(x=>x.Id==p.CatalogItemId).Select(x=>x.Code+" · "+x.Name).SingleAsync();
        var location=await db.StorageLocations.Where(x=>x.Id==p.StorageLocationId).Select(x=>x.Code+" · "+x.Name).SingleAsync();
        var balance=await db.StockBalances.Where(x=>x.CatalogItemId==p.CatalogItemId&&x.StorageLocationId==p.StorageLocationId).Select(x=>(decimal?)x.Quantity).SingleOrDefaultAsync()??0;
        var movement=await db.StockMovements.Where(x=>x.AdjustmentId==id).Select(x=>(Guid?)x.Id).SingleOrDefaultAsync();
        return new(p,item,location,balance,movement,false);
    }
    public void Add(InventoryCount count)=>db.InventoryCounts.Add(count);
    public void Add(AdjustmentProposal proposal)=>db.AdjustmentProposals.Add(proposal);
    public void ExpectVersion(InventoryCount c,byte[] version)=>db.Entry(c).Property(x=>x.RowVersion).OriginalValue=version;
    public void ExpectVersion(AdjustmentProposal p,byte[] version)=>db.Entry(p).Property(x=>x.RowVersion).OriginalValue=version;
}
