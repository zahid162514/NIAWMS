using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Tests;
public sealed class StockReviewRulesTests
{
    private readonly Guid author=Guid.NewGuid(),manager=Guid.NewGuid();
    private static byte[] V=>BitConverter.GetBytes(1L);
    private InventoryCount Count()=>new(Guid.NewGuid(),Guid.NewGuid(),"EA",25,V,author,DateTimeOffset.UtcNow){RowVersion=V};
    [Fact]public void CountFreezesObservedFactsAndRequiresIndependentDecision()
    {
        var c=Count();c.Submit(author,23,"Physical observation",V,DateTimeOffset.UtcNow);
        Assert.Equal(ReviewState.Submitted,c.State);Assert.Equal(-2,c.CountedQuantity-c.SnapshotQuantity);
        Assert.Equal("IndependentReviewRequired",Assert.Throws<RuleException>(()=>c.Decide(author,true,"Self",V,DateTimeOffset.UtcNow)).Code);
        Assert.Throws<RuleException>(()=>c.Submit(author,20,"Changed",V,DateTimeOffset.UtcNow));
        c.Decide(manager,true,"Verified discrepancy",V,DateTimeOffset.UtcNow);
        Assert.Equal(ReviewState.Posted,c.State);Assert.Equal(manager,c.ReviewerId);
        Assert.Throws<RuleException>(()=>c.Cancel(author,"Too late",V,DateTimeOffset.UtcNow));
    }
    [Fact]public void ZeroObservationAndCancellationOfSubmittedCountAreValid()
    {
        var c=Count();c.Submit(author,0,"No units physically found",V,DateTimeOffset.UtcNow);c.Cancel(author,"Recount needed",V,DateTimeOffset.UtcNow);
        Assert.Equal(ReviewState.Cancelled,c.State);Assert.Equal(0,c.CountedQuantity);Assert.Null(c.ReviewerId);
        Assert.Throws<RuleException>(()=>c.Decide(manager,true,"Cannot review cancelled",V,DateTimeOffset.UtcNow));
    }
    [Fact]public void WrongCounterStaleVersionAndFractionalWholeCountFail()
    {
        var c=Count();Assert.Throws<RuleException>(()=>c.Submit(manager,20,"Wrong owner",V,DateTimeOffset.UtcNow));
        Assert.Throws<RuleException>(()=>c.Submit(author,20,"Old form",BitConverter.GetBytes(2L),DateTimeOffset.UtcNow));
        Assert.Throws<RuleException>(()=>c.Submit(author,.5m,"Fractional each",V,DateTimeOffset.UtcNow));Assert.Equal(ReviewState.Draft,c.State);
    }
    [Fact]public void TransferShapeConservesQuantityAndKeepsBothSnapshots()
    {
        var from=Guid.NewGuid();var to=Guid.NewGuid();var m=StockMovement.Transfer(Guid.NewGuid(),author,DateTimeOffset.UtcNow,Guid.NewGuid(),from,to,30,"EA",70,30,"Replenish bin",null);
        Assert.Equal(2,m.Lines.Count);Assert.Equal(0,m.Lines.Sum(l=>l.SignedQuantity));Assert.Equal(70,m.Lines.Single(l=>l.StorageLocationId==from).BalanceAfter);
        Assert.Equal(30,m.Lines.Single(l=>l.StorageLocationId==to).BalanceAfter);
        Assert.Throws<RuleException>(()=>StockMovement.Transfer(Guid.NewGuid(),author,DateTimeOffset.UtcNow,Guid.NewGuid(),from,from,1,"EA",0,1,"Same bin",null));
    }
    [Fact]public void ProposalIsNonzeroAndCannotBeSelfReviewedOrDecidedTwice()
    {
        var p=new AdjustmentProposal(Guid.NewGuid(),Guid.NewGuid(),"M",-.333m,"Verified damage",author,null,DateTimeOffset.UtcNow){RowVersion=V};
        Assert.Throws<RuleException>(()=>p.Decide(author,true,"Self",V,DateTimeOffset.UtcNow));
        p.Decide(manager,false,"Recount first",V,DateTimeOffset.UtcNow);Assert.Equal(ReviewState.Rejected,p.State);
        Assert.Throws<RuleException>(()=>p.Decide(manager,true,"Late approval",V,DateTimeOffset.UtcNow));
        Assert.Throws<RuleException>(()=>new AdjustmentProposal(Guid.NewGuid(),Guid.NewGuid(),"EA",0,"Zero",author,null,DateTimeOffset.UtcNow));
    }
    [Fact]public void SnapshotCopiesVersionBytesAndTypedResultsAreAllowlisted()
    {
        var v=V;var c=new InventoryCount(Guid.NewGuid(),Guid.NewGuid(),"EA",0,v,author,DateTimeOffset.UtcNow);v[0]++;
        Assert.NotEqual(v,c.SnapshotRowVersion);
        var r=new OperationReceipt(author,"Stock.Count.Open.v1",Guid.NewGuid(),new string('A',64));r.Complete(c.Id,0,DateTimeOffset.UtcNow,"Count");Assert.Equal("Count",r.ResultKind);
        Assert.Throws<RuleException>(()=>new OperationReceipt(author,"Fixture",Guid.NewGuid(),new string('A',64)).Complete(c.Id,0,DateTimeOffset.UtcNow,"ExternalRedirect"));
    }
    [Fact]
    public void CountAndAdjustmentDecisionsPreserveFailurePrecedence()
    {
        var now = DateTimeOffset.UtcNow;
        var c = Count();
        c.Submit(author, 20, "Observed", V, now);
        var p = new AdjustmentProposal(Guid.NewGuid(), Guid.NewGuid(), "EA", -5, "Observed", author, null, now) { RowVersion = V };
        c.Decide(manager, false, "Recount", V, now);
        p.Decide(manager, false, "Recount", V, now);
        var stale = BitConverter.GetBytes(2L);
        foreach (Action<Guid, byte[]> decide in new Action<Guid, byte[]>[]
        {
            (reviewer, version) => c.Decide(reviewer, true, "", version, now),
            (reviewer, version) => p.Decide(reviewer, true, "", version, now)
        })
        {
            Assert.Equal("IndependentReviewRequired", Assert.Throws<RuleException>(() => decide(author, stale)).Code);
            Assert.Equal("Conflict", Assert.Throws<RuleException>(() => decide(manager, stale)).Code);
            Assert.Equal("InvalidReviewState", Assert.Throws<RuleException>(() => decide(manager, V)).Code);
        }
        Assert.Equal(ReviewState.Rejected, c.State);
        Assert.Equal(ReviewState.Rejected, p.State);
        Assert.Equal("Recount", c.DecisionReason);
        Assert.Equal("Recount", p.DecisionReason);
    }
}

