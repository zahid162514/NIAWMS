using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Domain.Inventory;
public enum ReviewState { Draft=1,Submitted=2,Posted=3,Rejected=4,Cancelled=5 }
public sealed class InventoryCount
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid CatalogItemId {get;private set;}
    public Guid StorageLocationId {get;private set;}
    public string UnitCode {get;private set;}="";
    public decimal SnapshotQuantity {get;private set;}
    public byte[] SnapshotRowVersion {get;private set;}=[];
    public decimal? CountedQuantity {get;private set;}
    public Guid CounterId {get;private set;}
    public DateTimeOffset OpenedAtUtc {get;private set;}
    public DateTimeOffset? SubmittedAtUtc {get;private set;}
    public ReviewState State {get;private set;}=ReviewState.Draft;
    public string Reason {get;private set;}="";
    public Guid? ReviewerId {get;private set;}
    public DateTimeOffset? DecidedAtUtc {get;private set;}
    public string DecisionReason {get;private set;}="";
    public byte[] RowVersion {get;set;}=[];
    private InventoryCount(){}
    public InventoryCount(Guid item,Guid location,string unit,decimal quantity,byte[] snapshotVersion,Guid counter,DateTimeOffset now)
    {
        if(item==Guid.Empty||location==Guid.Empty||counter==Guid.Empty||snapshotVersion.Length!=8)throw new RuleException("InvalidCountSnapshot");
        ReviewRules.Nonnegative(quantity,unit);
        CatalogItemId=item;StorageLocationId=location;UnitCode=unit;SnapshotQuantity=quantity;SnapshotRowVersion=snapshotVersion.ToArray();CounterId=counter;OpenedAtUtc=now;
    }
    public void Submit(Guid actor,decimal observed,string reason,byte[] version,DateTimeOffset now)
    {
        ReviewRules.Owner(CounterId,actor);CatalogRules.RequireVersion(RowVersion,version);
        if(State!=ReviewState.Draft)throw new RuleException("InvalidReviewState");
        ReviewRules.Nonnegative(observed,UnitCode);
        Reason=StockMovement.Text(reason,500);CountedQuantity=observed;SubmittedAtUtc=now;State=ReviewState.Submitted;
    }
    public void Cancel(Guid actor,string reason,byte[] version,DateTimeOffset now)
    {
        ReviewRules.Owner(CounterId,actor);CatalogRules.RequireVersion(RowVersion,version);
        if(State is not (ReviewState.Draft or ReviewState.Submitted))throw new RuleException("InvalidReviewState");
        DecisionReason=StockMovement.Text(reason,500);State=ReviewState.Cancelled;DecidedAtUtc=now;
    }
    public void Decide(Guid reviewer,bool approve,string reason,byte[] version,DateTimeOffset now)
    {
        ReviewRules.RequireDecision(CounterId, reviewer, RowVersion, version, State);
        DecisionReason=StockMovement.Text(reason,500);ReviewerId=reviewer;DecidedAtUtc=now;State=approve?ReviewState.Posted:ReviewState.Rejected;
    }
}
public sealed class AdjustmentProposal
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid CatalogItemId {get;private set;}
    public Guid StorageLocationId {get;private set;}
    public string UnitCode {get;private set;}="";
    public decimal Delta {get;private set;}
    public string Reason {get;private set;}="";
    public Guid ProposerId {get;private set;}
    public DateTimeOffset SubmittedAtUtc {get;private set;}
    public Guid? RelatedMovementId {get;private set;}
    public ReviewState State {get;private set;}=ReviewState.Submitted;
    public Guid? ReviewerId {get;private set;}
    public string DecisionReason {get;private set;}="";
    public DateTimeOffset? DecidedAtUtc {get;private set;}
    public byte[] RowVersion {get;set;}=[];
    private AdjustmentProposal(){}
    public AdjustmentProposal(Guid item,Guid location,string unit,decimal delta,string reason,Guid proposer,Guid? related,DateTimeOffset now)
    {
        if(item==Guid.Empty||location==Guid.Empty||proposer==Guid.Empty)throw new RuleException("InvalidStockTarget");
        StockQuantity.Require(delta,unit,true);Reason=StockMovement.Text(reason,500);
        CatalogItemId=item;StorageLocationId=location;UnitCode=unit;Delta=delta;ProposerId=proposer;RelatedMovementId=related;SubmittedAtUtc=now;
    }
    public void Decide(Guid reviewer,bool approve,string reason,byte[] version,DateTimeOffset now)
    {
        ReviewRules.RequireDecision(ProposerId, reviewer, RowVersion, version, State);
        DecisionReason=StockMovement.Text(reason,500);ReviewerId=reviewer;DecidedAtUtc=now;State=approve?ReviewState.Posted:ReviewState.Rejected;
    }
}
public static class ReviewRules
{
    public static void Owner(Guid owner,Guid actor){if(owner!=actor)throw new RuleException("Forbidden");}
    public static void Independent(Guid author,Guid reviewer){if(author==reviewer)throw new RuleException("IndependentReviewRequired");}
    internal static void RequireDecision(Guid author, Guid reviewer, byte[] current, byte[] expected, ReviewState state)
    {
        Independent(author, reviewer);
        CatalogRules.RequireVersion(current, expected);
        if (state != ReviewState.Submitted) throw new RuleException("InvalidReviewState");
    }

    public static void Nonnegative(decimal value,string unit)
    {
        if(value<0)throw new RuleException("InvalidQuantity");
        if(value==0){StockQuantity.Require(1,unit);return;}
        StockQuantity.Require(value,unit);
    }
}
public sealed partial class StockMovement
{
    public static StockMovement Transfer(Guid receipt,Guid actor,DateTimeOffset now,Guid item,Guid from,Guid to,decimal quantity,string unit,
        decimal fromAfter,decimal toAfter,string reason,Guid? related)
    {
        StockQuantity.Require(quantity,unit);
        if(from==to||item==Guid.Empty||from==Guid.Empty||to==Guid.Empty)throw new RuleException("InvalidTransfer");
        var movement=Header(StockMovementType.Transfer,receipt,actor,now,reason);
        ReviewRules.Nonnegative(fromAfter,unit);ReviewRules.Nonnegative(toAfter,unit);
        movement.RelatedMovementId=related;
        movement._lines.Add(new(movement.Id,item,from,-quantity,unit,fromAfter));
        movement._lines.Add(new(movement.Id,item,to,quantity,unit,toAfter));
        return movement;
    }
    public static StockMovement Adjustment(Guid receipt,Guid actor,DateTimeOffset now,Guid item,Guid location,decimal delta,string unit,decimal after,
        string reason,Guid? count,Guid? proposal,Guid? related=null)
    {
        if((count is null)==(proposal is null)||item==Guid.Empty||location==Guid.Empty)throw new RuleException("InvalidAdjustment");
        StockQuantity.Require(delta,unit,true);ReviewRules.Nonnegative(after,unit);
        var movement=Header(StockMovementType.Adjustment,receipt,actor,now,reason);
        movement.CountId=count;movement.AdjustmentId=proposal;movement.RelatedMovementId=related;
        movement._lines.Add(new(movement.Id,item,location,delta,unit,after));
        return movement;
    }
    private static StockMovement Header(StockMovementType type,Guid receipt,Guid actor,DateTimeOffset now,string reason)
    {
        if(receipt==Guid.Empty||actor==Guid.Empty)throw new RuleException("InvalidStockTarget");
        var movement=new StockMovement{Type=type,OperationReceiptId=receipt,ActorId=actor,PostedAtUtc=now,
            BusinessDate=DateOnly.FromDateTime(now.UtcDateTime.AddHours(6)),Reason=Text(reason,500)};
        movement.Reference="STK-"+movement.Id.ToString("N");return movement;
    }
}

