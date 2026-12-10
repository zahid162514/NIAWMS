using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Inventory;
namespace NIAWMS.TestSupport;
public sealed partial class SyntheticWorkspace:IStockReviewStore
{
    public Dictionary<Guid,InventoryCount> Counts {get;}=[];
    public Dictionary<Guid,AdjustmentProposal> Proposals {get;}=[];
    public Task<InventoryCount?> CountAsync(Guid id,bool forUpdate=false)=>Task.FromResult(Counts.GetValueOrDefault(id));
    public Task<AdjustmentProposal?> AdjustmentAsync(Guid id,bool forUpdate=false)=>Task.FromResult(Proposals.GetValueOrDefault(id));
    public Task<Page<CountRow>> CountsAsync(ReviewSearch s,Guid actor)
    {
        var rows=Counts.Values.Where(c=>(c.State!=ReviewState.Draft||c.CounterId==actor)&&(!s.Mine||c.CounterId==actor)&&(!s.PendingOnly||c.State==ReviewState.Submitted))
            .OrderByDescending(c=>c.OpenedAtUtc).ThenByDescending(c=>c.Id)
            .Select(c=>new CountRow(c.Id,Items[c.CatalogItemId].Name,Locations[c.StorageLocationId].Name,c.SnapshotQuantity,c.CountedQuantity,c.UnitCode,c.State,c.CounterId,c.OpenedAtUtc)).ToArray();
        return Task.FromResult(new Page<CountRow>(rows.Skip((s.Page-1)*25).Take(25).ToArray(),rows.Length,s.Page));
    }
    public Task<Page<AdjustmentRow>> AdjustmentsAsync(ReviewSearch s,Guid actor)
    {
        var rows=Proposals.Values.Where(p=>(!s.Mine||p.ProposerId==actor)&&(!s.PendingOnly||p.State==ReviewState.Submitted)).OrderByDescending(p=>p.SubmittedAtUtc).ThenByDescending(p=>p.Id)
            .Select(p=>new AdjustmentRow(p.Id,Items[p.CatalogItemId].Name,Locations[p.StorageLocationId].Name,p.Delta,p.UnitCode,p.State,p.ProposerId,p.SubmittedAtUtc)).ToArray();
        return Task.FromResult(new Page<AdjustmentRow>(rows.Skip((s.Page-1)*25).Take(25).ToArray(),rows.Length,s.Page));
    }
    public Task<CountDetails?> CountDetailsAsync(Guid id)
    {
        if(!Counts.TryGetValue(id,out var c))return Task.FromResult<CountDetails?>(null);
        return Task.FromResult<CountDetails?>(new(c,Items[c.CatalogItemId].Code+" · "+Items[c.CatalogItemId].Name,Locations[c.StorageLocationId].Code+" · "+Locations[c.StorageLocationId].Name,
            Balances[(c.CatalogItemId,c.StorageLocationId)].Quantity,Movements.Values.FirstOrDefault(m=>m.CountId==id)?.Id,false,false,false){IsStale=!Balances[(c.CatalogItemId,c.StorageLocationId)].RowVersion.SequenceEqual(c.SnapshotRowVersion)});
    }
    public Task<AdjustmentDetails?> AdjustmentDetailsAsync(Guid id)
    {
        if(!Proposals.TryGetValue(id,out var p))return Task.FromResult<AdjustmentDetails?>(null);
        return Task.FromResult<AdjustmentDetails?>(new(p,Items[p.CatalogItemId].Code+" · "+Items[p.CatalogItemId].Name,Locations[p.StorageLocationId].Code+" · "+Locations[p.StorageLocationId].Name,
            Balances.GetValueOrDefault((p.CatalogItemId,p.StorageLocationId))?.Quantity??0,Movements.Values.FirstOrDefault(m=>m.AdjustmentId==id)?.Id,false));
    }
    public void Add(InventoryCount count){count.RowVersion=Next();Counts.Add(count.Id,count);}
    public void Add(AdjustmentProposal proposal){proposal.RowVersion=Next();Proposals.Add(proposal.Id,proposal);}
    public void ExpectVersion(InventoryCount c,byte[] version){CatalogRules.RequireVersion(c.RowVersion,version);c.RowVersion=Next();}
    public void ExpectVersion(AdjustmentProposal p,byte[] version){CatalogRules.RequireVersion(p.RowVersion,version);p.RowVersion=Next();}
}
