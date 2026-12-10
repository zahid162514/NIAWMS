using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Application.Inventory;
public sealed class StockReviewService(IStockReviewStore reviews,IStockStore stock,IStockPostingService posting,IIdempotentExecutor executor,
    IReferenceGuard guard,ICurrentActor current,IAuditWriter audit,IClock clock):IStockReviewService
{
    private async Task<ActorContext> Actor(bool write=false,bool review=false)
    {var actor=await current.RequireAsync();if(write||review)StockReviewPolicy.Require(actor,review);else StockPermissions.Require(actor);return actor;}
    private static string Version(byte[] version)=>Convert.ToBase64String(version);
    private static string Id(Guid value)=>value.ToString("D");
    private static OperationRequest Request(ActorContext actor,string name,Guid key,params string?[] fields)
    => StockPayload.CreateRequest(actor, name, key, fields);
    public async Task<Page<CountRow>> CountsAsync(ReviewSearch search)
    {var actor=await Actor();return await reviews.CountsAsync(search with{Page=Math.Clamp(search.Page,1,10000)},actor.UserId);}
    public async Task<Page<AdjustmentRow>> AdjustmentsAsync(ReviewSearch search)
    {var actor=await Actor();return await reviews.AdjustmentsAsync(search with{Page=Math.Clamp(search.Page,1,10000)},actor.UserId);}
    public async Task<CountDetails> CountAsync(Guid id)
    {
        var actor=await Actor();var data=await reviews.CountDetailsAsync(id)??throw new RuleException("NotFound");
        if(data.Count.State==ReviewState.Draft&&data.Count.CounterId!=actor.UserId)throw new RuleException("NotFound");
        var post=actor.Permissions.Contains(StockPermissions.Post)&&actor.MfaSatisfied;
        return data with{CanPost=post,CanSubmit=post&&data.Count.CounterId==actor.UserId&&data.Count.State==ReviewState.Draft,
            CanCancel=post&&data.Count.CounterId==actor.UserId&&data.Count.State is ReviewState.Draft or ReviewState.Submitted,
            CanReview=post&&actor.Permissions.Contains(StockPermissions.Review)&&data.Count.CounterId!=actor.UserId&&data.Count.State==ReviewState.Submitted};
    }
    public async Task<AdjustmentDetails> AdjustmentAsync(Guid id)
    {
        var actor=await Actor();var data=await reviews.AdjustmentDetailsAsync(id)??throw new RuleException("NotFound");
        return data with{CanReview=actor.MfaSatisfied&&actor.Permissions.Contains(StockPermissions.Review)&&data.Proposal.ProposerId!=actor.UserId&&data.Proposal.State==ReviewState.Submitted};
    }
    public async Task<PostedOperation> TransferAsync(TransferStockCommand command)
    {
        var actor=await Actor(true);StockQuantity.Require(command.Quantity,"M");
        if(command.FromId==command.ToId)throw new RuleException("InvalidTransfer");
        var reason=StockMovement.Text(command.Reason,500);
        var request=Request(actor,"Stock.Transfer.v1",command.OperationKey,"transfer-v1",Id(command.ItemId),Id(command.FromId),Id(command.ToId),
            StockPayload.Number(command.Quantity),reason,command.RelatedMovementId?.ToString("D"));
        return await executor.ExecuteAsync(request,id=>posting.TransferAsync(id,actor,command with{Reason=reason}));
    }
    public async Task<OperationResult> OpenCountAsync(OpenCountCommand command)
    {
        var actor=await Actor(true);
        return await executor.ExecuteResultAsync(Request(actor,"Stock.Count.Open.v1",command.OperationKey,"count-open-v1",Id(command.ItemId),Id(command.LocationId)),
            id=>posting.OpenCountAsync(id,actor,command));
    }
    public async Task<OperationResult> SubmitCountAsync(SubmitCountCommand command)
    {
        var actor=await Actor(true);var facts=await reviews.CountAsync(command.Id)??throw new RuleException("NotFound");
        ReviewRules.Owner(facts.CounterId,actor.UserId);ReviewRules.Nonnegative(command.CountedQuantity,facts.UnitCode);
        var reason=StockMovement.Text(command.Reason,500);
        return await executor.ExecuteResultAsync(Request(actor,"Stock.Count.Submit.v1",command.OperationKey,"count-submit-v1",Id(command.Id),Version(command.Version),StockPayload.Number(command.CountedQuantity),reason),async id=>{
            var count=await reviews.CountAsync(command.Id,true)??throw new RuleException("NotFound");
            count.Submit(actor.UserId,command.CountedQuantity,reason,command.Version,clock.UtcNow);reviews.ExpectVersion(count,command.Version);
            audit.Stage(actor.UserId,"CountSubmitted","InventoryCount",count.Id,reason);return new(count.Id,count.SnapshotQuantity,"Count");
        });
    }
    public async Task<OperationResult> CancelCountAsync(CancelCountCommand command)
    {
        var actor=await Actor(true);var facts=await reviews.CountAsync(command.Id)??throw new RuleException("NotFound");ReviewRules.Owner(facts.CounterId,actor.UserId);
        var reason=StockMovement.Text(command.Reason,500);
        return await executor.ExecuteResultAsync(Request(actor,"Stock.Count.Cancel.v1",command.OperationKey,"count-cancel-v1",Id(command.Id),Version(command.Version),reason),async id=>{
            var count=await reviews.CountAsync(command.Id,true)??throw new RuleException("NotFound");
            count.Cancel(actor.UserId,reason,command.Version,clock.UtcNow);reviews.ExpectVersion(count,command.Version);
            audit.Stage(actor.UserId,"CountCancelled","InventoryCount",count.Id,reason);return new(count.Id,count.SnapshotQuantity,"Count");
        });
    }
    public async Task<OperationResult> DecideCountAsync(CountDecisionCommand command)
    {
        var actor=await Actor(review:true);var facts=await reviews.CountAsync(command.Id)??throw new RuleException("NotFound");ReviewRules.Independent(facts.CounterId,actor.UserId);
        var reason=StockMovement.Text(command.Reason,500);var normalized=command with{Reason=reason};
        return await executor.ExecuteResultAsync(Request(actor,"Stock.Count.Decide.v1",command.OperationKey,"count-decide-v1",Id(command.Id),Version(command.Version),command.Approve.ToString(),reason),async id=>{
            if(command.Approve)return await posting.PostCountAsync(id,actor,facts,normalized);
            var count=await reviews.CountAsync(command.Id,true)??throw new RuleException("NotFound");
            count.Decide(actor.UserId,false,reason,command.Version,clock.UtcNow);reviews.ExpectVersion(count,command.Version);
            audit.Stage(actor.UserId,"CountRejected","InventoryCount",count.Id,reason);return new(count.Id,count.SnapshotQuantity,"Count");
        });
    }
    public async Task<OperationResult> SubmitAdjustmentAsync(SubmitAdjustmentCommand command)
    {
        var actor=await Actor(true);StockQuantity.Require(command.Delta,"M",true);var reason=StockMovement.Text(command.Reason,500);
        return await executor.ExecuteResultAsync(Request(actor,"Stock.Adjustment.Submit.v1",command.OperationKey,"adjustment-submit-v1",Id(command.ItemId),Id(command.LocationId),
            StockPayload.Number(command.Delta),reason,command.RelatedMovementId?.ToString("D")),async id=>{
            await guard.GuardAsync([],[command.ItemId],[],[command.LocationId]);
            var target=await stock.TargetAsync(command.ItemId,command.LocationId)??throw new RuleException("InvalidStockTarget");
            if(command.RelatedMovementId is {} related)
            {
                var movement=await stock.MovementAsync(related)??throw new RuleException("NotFound");
                if(!movement.Movement.Lines.Any(l=>l.CatalogItemId==command.ItemId&&l.StorageLocationId==command.LocationId))throw new RuleException("InvalidRelatedMovement");
            }
            var proposal=new AdjustmentProposal(command.ItemId,command.LocationId,target.Item.Unit!,command.Delta,reason,actor.UserId,command.RelatedMovementId,clock.UtcNow);
            reviews.Add(proposal);audit.Stage(actor.UserId,"AdjustmentSubmitted","AdjustmentProposal",proposal.Id,reason);
            return new(proposal.Id,target.Balance,"Adjustment");
        });
    }
    public async Task<OperationResult> DecideAdjustmentAsync(AdjustmentDecisionCommand command)
    {
        var actor=await Actor(review:true);var facts=await reviews.AdjustmentAsync(command.Id)??throw new RuleException("NotFound");ReviewRules.Independent(facts.ProposerId,actor.UserId);
        var reason=StockMovement.Text(command.Reason,500);var normalized=command with{Reason=reason};
        return await executor.ExecuteResultAsync(Request(actor,"Stock.Adjustment.Decide.v1",command.OperationKey,"adjustment-decide-v1",Id(command.Id),Version(command.Version),command.Approve.ToString(),reason),async id=>{
            if(command.Approve)return await posting.PostAdjustmentAsync(id,actor,facts,normalized);
            var proposal=await reviews.AdjustmentAsync(command.Id,true)??throw new RuleException("NotFound");
            proposal.Decide(actor.UserId,false,reason,command.Version,clock.UtcNow);reviews.ExpectVersion(proposal,command.Version);
            audit.Stage(actor.UserId,"AdjustmentRejected","AdjustmentProposal",proposal.Id,reason);
            return new(proposal.Id,(await stock.BalanceAsync(proposal.CatalogItemId,proposal.StorageLocationId))?.Quantity??0,"Adjustment");
        });
    }
}

