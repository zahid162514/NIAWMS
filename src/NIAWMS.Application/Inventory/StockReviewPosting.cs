using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Application.Inventory;
public sealed partial class StockPostingService
{
    private async Task<CatalogItem> Prepare(Guid itemId,params Guid[] locationIds)
    {
        await guard.GuardAsync([],[itemId],[],locationIds);
        var item=await catalog.ItemAsync(itemId);
        if(item is not {IsActive:true,TrackingType:TrackingType.Quantity})throw new RuleException("QuantityItemRequired");
        if(await catalog.CategoryAsync(item.CategoryId) is not {IsActive:true})throw new RuleException("ActiveCategoryRequired");
        foreach(var id in locationIds.Distinct())
        {
            var location=await catalog.LocationAsync(id);
            if(location is not {IsActive:true}||await catalog.WarehouseAsync(location.WarehouseId) is not {IsActive:true})throw new RuleException("ActiveLocationRequired");
        }
        return item;
    }
    private async Task<StockBalance> Balance(Guid item,Guid location)
    {
        var balance=await store.BalanceAsync(item,location);if(balance is not null)return balance;
        balance=new(item,location);balance.Touch(clock.UtcNow);store.Add(balance);return balance;
    }
    public async Task<PostedOperation> TransferAsync(Guid receipt,ActorContext actor,TransferStockCommand command)
    {
        StockReviewPolicy.Require(actor);
        if(command.FromId==command.ToId)throw new RuleException("InvalidTransfer");
        var item=await Prepare(command.ItemId,command.FromId,command.ToId);StockQuantity.Require(command.Quantity,item.UnitCode);
        var fromLocation=(await catalog.LocationAsync(command.FromId))!;var toLocation=(await catalog.LocationAsync(command.ToId))!;
        if(fromLocation.WarehouseId!=toLocation.WarehouseId)throw new RuleException("InvalidTransfer");
        if(command.RelatedMovementId is {} related)
        {
            var original=(await store.MovementAsync(related)??throw new RuleException("NotFound")).Movement;
            if(original.Type!=StockMovementType.Transfer||original.Lines.Count!=2
                ||!original.Lines.Any(l=>l.CatalogItemId==item.Id&&l.StorageLocationId==command.FromId&&l.SignedQuantity>0)
                ||!original.Lines.Any(l=>l.CatalogItemId==item.Id&&l.StorageLocationId==command.ToId&&l.SignedQuantity<0))throw new RuleException("InvalidRelatedMovement");
        }
        var balances=new Dictionary<Guid,StockBalance>();
        foreach(var location in new[]{command.FromId,command.ToId}.Order())balances.Add(location,await Balance(item.Id,location));
        var from=balances[command.FromId];var to=balances[command.ToId];var now=clock.UtcNow;
        from.ApplyDelta(-command.Quantity,item.UnitCode,now);store.Touch(from,from.RowVersion,now);
        to.ApplyDelta(command.Quantity,item.UnitCode,now);store.Touch(to,to.RowVersion,now);
        var movement=StockMovement.Transfer(receipt,actor.UserId,now,item.Id,command.FromId,command.ToId,command.Quantity,item.UnitCode,
            from.Quantity,to.Quantity,command.Reason,command.RelatedMovementId);
        store.Add(movement);audit.Stage(actor.UserId,"StockTransferred","StockMovement",movement.Id,command.Reason);
        return new(movement.Id,from.Quantity);
    }
    public async Task<OperationResult> OpenCountAsync(Guid receipt,ActorContext actor,OpenCountCommand command)
    {
        StockReviewPolicy.Require(actor);var item=await Prepare(command.ItemId,command.LocationId);
        var balance=await Balance(item.Id,command.LocationId);
        // A previously unseen pair needs a real rowversion before capturing its zero snapshot.
        await store.FlushAsync();
        var count=new InventoryCount(item.Id,command.LocationId,item.UnitCode,balance.Quantity,balance.RowVersion,actor.UserId,clock.UtcNow);
        reviews.Add(count);audit.Stage(actor.UserId,"CountOpened","InventoryCount",count.Id);
        return new(count.Id,balance.Quantity,"Count");
    }
    public async Task<OperationResult> PostCountAsync(Guid receipt,ActorContext actor,InventoryCount facts,CountDecisionCommand command)
    {
        StockReviewPolicy.Require(actor,true);var item=await Prepare(facts.CatalogItemId,facts.StorageLocationId);
        var count=await reviews.CountAsync(command.Id,true)??throw new RuleException("NotFound");
        ReviewRules.Independent(count.CounterId,actor.UserId);
        var balance=await store.BalanceAsync(item.Id,count.StorageLocationId)??throw new RuleException("StaleSnapshot");
        if(!balance.RowVersion.SequenceEqual(count.SnapshotRowVersion))throw new RuleException("StaleSnapshot");
        count.Decide(actor.UserId,true,command.Reason,command.Version,clock.UtcNow);reviews.ExpectVersion(count,command.Version);
        var delta=count.CountedQuantity!.Value-count.SnapshotQuantity;var now=clock.UtcNow;
        if(delta!=0)
        {
            balance.ApplyDelta(delta,item.UnitCode,now);
        }
        // Force UPDATE with the snapshot rowversion even if delta or timestamp has not changed.
        store.Touch(balance,count.SnapshotRowVersion,now);
        if(delta!=0)store.Add(StockMovement.Adjustment(receipt,actor.UserId,now,item.Id,count.StorageLocationId,delta,item.UnitCode,balance.Quantity,count.Reason,count.Id,null));
        audit.Stage(actor.UserId,"CountPosted","InventoryCount",count.Id,command.Reason);
        return new(count.Id,balance.Quantity,"Count");
    }
    public async Task<OperationResult> PostAdjustmentAsync(Guid receipt,ActorContext actor,AdjustmentProposal facts,AdjustmentDecisionCommand command)
    {
        StockReviewPolicy.Require(actor,true);var item=await Prepare(facts.CatalogItemId,facts.StorageLocationId);
        var proposal=await reviews.AdjustmentAsync(command.Id,true)??throw new RuleException("NotFound");
        proposal.Decide(actor.UserId,true,command.Reason,command.Version,clock.UtcNow);reviews.ExpectVersion(proposal,command.Version);
        var balance=await Balance(item.Id,proposal.StorageLocationId);balance.ApplyDelta(proposal.Delta,item.UnitCode,clock.UtcNow);
        store.Add(StockMovement.Adjustment(receipt,actor.UserId,clock.UtcNow,item.Id,proposal.StorageLocationId,proposal.Delta,item.UnitCode,balance.Quantity,
            proposal.Reason,null,proposal.Id,proposal.RelatedMovementId));
        audit.Stage(actor.UserId,"AdjustmentPosted","AdjustmentProposal",proposal.Id,command.Reason);
        return new(proposal.Id,balance.Quantity,"Adjustment");
    }
}

