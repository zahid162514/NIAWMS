using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;
public sealed class StockReviewServiceTests
{
    private readonly SyntheticWorkspace data=new();private readonly FixedActor actor=new("WarehouseOperator");
    private IStockPostingService Posting=>new StockPostingService(data,data,data,data,data,data);
    private IStockService Stock=>new StockService(data,Posting,data,actor,data);
    private IStockReviewService App=>new StockReviewService(data,data,Posting,data,data,actor,data,data);
    private Guid Item=>data.Items.Values.Single(x=>x.Code=="HDMI").Id;
    private Guid A=>data.Locations.Values.Single(x=>x.Code=="A").Id;private Guid B=>data.Locations.Values.Single(x=>x.Code=="B").Id;
    private Task<PostedOperation> Receive(decimal q,Guid? bin=null)=>Stock.ReceiveAsync(new(Item,bin??A,q,"Synthetic opening",DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6)),Guid.NewGuid()));
    private TransferStockCommand Transfer(decimal q=30)=>new(Item,A,B,q,"Replenish supply bin",null,Guid.NewGuid());
    private async Task<InventoryCount> Submitted(decimal observed,Guid? bin=null)
    {
        var opened=await App.OpenCountAsync(new(Item,bin??B,Guid.NewGuid()));var c=data.Counts[opened.Id];
        await App.SubmitCountAsync(new(c.Id,observed,"Physical observation",c.RowVersion.ToArray(),Guid.NewGuid()));return data.Counts[c.Id];
    }
    private void Manager()=>actor.Actor=FixedActor.ForRole("WarehouseManager");
    [Fact]public async Task FullAcceptanceFlowPreservesConservationAndPostsReviewedDiscrepancy()
    {
        await Receive(100);var command=Transfer();var transfer=await App.TransferAsync(command);Assert.Equal(transfer,await App.TransferAsync(command));
        await Stock.IssueAsync(new(Item,B,5,null,SyntheticPeople.ProductionId,"Synthetic consumption",Guid.NewGuid()));
        var c=await Submitted(23);Manager();var result=await App.DecideCountAsync(new(c.Id,c.RowVersion.ToArray(),true,"Independent verification",Guid.NewGuid()));
        Assert.Equal("Count",result.Kind);Assert.Equal(70,data.Balances[(Item,A)].Quantity);Assert.Equal(23,data.Balances[(Item,B)].Quantity);
        Assert.Equal(93,data.Balances.Values.Sum(x=>x.Quantity));Assert.Equal(93,data.Movements.Values.SelectMany(x=>x.Lines).Sum(x=>x.SignedQuantity));
        var adjustment=Assert.Single(data.Movements.Values,m=>m.CountId==c.Id);Assert.Equal(-2,adjustment.Lines.Single().SignedQuantity);
    }
    [Fact]public async Task FailureBetweenLegsAndBeforeCompletionRestoresAllFixtureEffects()
    {
        await Receive(100);var command=Transfer();data.FailAfterTouch=true;
        await Assert.ThrowsAsync<IOException>(()=>App.TransferAsync(command));Assert.Equal(100,data.Balances[(Item,A)].Quantity);Assert.False(data.Balances.ContainsKey((Item,B)));
        data.FailAfterTouch=false;data.FailBeforeCompletion=true;
        await Assert.ThrowsAsync<IOException>(()=>App.TransferAsync(command));Assert.Equal(100,data.Balances[(Item,A)].Quantity);Assert.Single(data.Movements);
        data.FailBeforeCompletion=false;await App.TransferAsync(command);Assert.Equal(70,data.Balances[(Item,A)].Quantity);Assert.Equal(30,data.Balances[(Item,B)].Quantity);
    }
    [Fact]public async Task StaleCountFailsEvenWhenLaterMovementsRestoreTheQuantity()
    {
        await Receive(25,B);var c=await Submitted(23);var version=c.RowVersion.ToArray();await Receive(1,B);
        await Stock.IssueAsync(new(Item,B,1,null,SyntheticPeople.ProductionId,"Restore quantity",Guid.NewGuid()));
        Assert.Equal(25,data.Balances[(Item,B)].Quantity);Manager();
        Assert.Equal("StaleSnapshot",(await Assert.ThrowsAsync<RuleException>(()=>App.DecideCountAsync(new(c.Id,version,true,"Should fail",Guid.NewGuid())))).Code);
        Assert.Equal(ReviewState.Submitted,data.Counts[c.Id].State);Assert.DoesNotContain(data.Movements.Values,m=>m.CountId==c.Id);
        actor.Actor=FixedActor.ForRole("WarehouseOperator");await App.CancelCountAsync(new(c.Id,version,"Recount after stock movement",Guid.NewGuid()));
        Assert.Equal(ReviewState.Cancelled,data.Counts[c.Id].State);
    }
    [Fact]public async Task ZeroVarianceChangesVersionWithoutMovementAndInvalidatesOtherSnapshots()
    {
        await Receive(25,B);var first=await Submitted(25);var second=await Submitted(25);var before=data.Balances[(Item,B)].RowVersion.ToArray();var movements=data.Movements.Count;
        Manager();await App.DecideCountAsync(new(first.Id,first.RowVersion.ToArray(),true,"Verified zero variance",Guid.NewGuid()));
        Assert.Equal(movements,data.Movements.Count);Assert.NotEqual(before,data.Balances[(Item,B)].RowVersion);Assert.Equal(ReviewState.Posted,data.Counts[first.Id].State);
        await Assert.ThrowsAsync<RuleException>(()=>App.DecideCountAsync(new(second.Id,second.RowVersion.ToArray(),true,"Stale after zero count",Guid.NewGuid())));
        Assert.Contains(data.Audit,a=>a.EntityType=="InventoryCount"&&a.EntityId==first.Id&&a.Action=="CountPosted");
    }
    [Fact]public async Task NoBalanceCountStartsAtZeroAndDoesNotInventLedgerStock()
    {
        var result=await App.OpenCountAsync(new(Item,B,Guid.NewGuid()));var c=data.Counts[result.Id];
        Assert.Equal(0,c.SnapshotQuantity);Assert.Equal(8,c.SnapshotRowVersion.Length);Assert.Empty(data.Movements);
        await App.SubmitCountAsync(new(c.Id,2,"Found unrecorded units",c.RowVersion,Guid.NewGuid()));Manager();
        await App.DecideCountAsync(new(c.Id,c.RowVersion,true,"Independent physical confirmation",Guid.NewGuid()));Assert.Equal(2,data.Balances[(Item,B)].Quantity);
    }
    [Fact]public async Task ManagerCannotReviewOwnWorkOrUseRoleCombinationToBypassIt()
    {
        Manager();var count=await Submitted(0);var key=Guid.NewGuid();
        Assert.Equal("IndependentReviewRequired",(await Assert.ThrowsAsync<RuleException>(()=>App.DecideCountAsync(new(count.Id,count.RowVersion,true,"Self",key)))).Code);
        var proposal=await App.SubmitAdjustmentAsync(new(Item,B,1,"Self proposal",null,Guid.NewGuid()));
        Assert.Throws<RuleException>(()=>ReviewRules.Independent(data.Proposals[proposal.Id].ProposerId,actor.Actor.UserId));
        await Assert.ThrowsAsync<RuleException>(()=>App.DecideAdjustmentAsync(new(proposal.Id,data.Proposals[proposal.Id].RowVersion,true,"Self",Guid.NewGuid())));
    }
    [Theory][InlineData("WarehouseOperator")][InlineData("Auditor")][InlineData("Employee")][InlineData("SystemAdministrator")]
    public async Task OnlyDifferentWarehouseManagerCanApprove(string role)
    {
        var c=await Submitted(0);actor.Actor=FixedActor.ForRole(role);
        Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.DecideCountAsync(new(c.Id,c.RowVersion,true,"Forged review",Guid.NewGuid())))).Code);
        Assert.Equal(ReviewState.Submitted,data.Counts[c.Id].State);
    }
    [Fact]public async Task NegativeProposalRechecksLiveStockAndFailureDoesNotDecideIt()
    {
        await Receive(5,B);var proposed=await App.SubmitAdjustmentAsync(new(Item,B,-7,"Damage discrepancy",null,Guid.NewGuid()));var p=data.Proposals[proposed.Id];var version=p.RowVersion.ToArray();
        Manager();await Assert.ThrowsAsync<RuleException>(()=>App.DecideAdjustmentAsync(new(p.Id,version,true,"Approve despite shortage",Guid.NewGuid())));
        Assert.Equal(ReviewState.Submitted,data.Proposals[p.Id].State);Assert.Equal(5,data.Balances[(Item,B)].Quantity);
        await App.DecideAdjustmentAsync(new(p.Id,version,false,"Recount instead",Guid.NewGuid()));Assert.Equal(ReviewState.Rejected,data.Proposals[p.Id].State);
    }
    [Fact]public async Task AdjustmentPostingAndReviewReplayAreExactlyOnceAndSubmittedFactsStayFixed()
    {
        await Receive(5,B);var proposed=await App.SubmitAdjustmentAsync(new(Item,B,-2,"Verified disposal",null,Guid.NewGuid()));var p=data.Proposals[proposed.Id];Manager();
        var command=new AdjustmentDecisionCommand(p.Id,p.RowVersion.ToArray(),true,"Independent review",Guid.NewGuid());
        var first=await App.DecideAdjustmentAsync(command);Assert.Equal(first,await App.DecideAdjustmentAsync(command));
        Assert.Equal(3,data.Balances[(Item,B)].Quantity);Assert.Single(data.Movements.Values,m=>m.AdjustmentId==p.Id);
        await Assert.ThrowsAsync<RuleException>(()=>App.DecideAdjustmentAsync(command with{Reason="Changed intent"}));
        Assert.Equal(-2,data.Proposals[p.Id].Delta);Assert.Equal("Verified disposal",data.Proposals[p.Id].Reason);
    }
    [Fact]public async Task LinkedCompensationReversesBinsAndRejectsUnrelatedLinks()
    {
        await Receive(100);var moved=await App.TransferAsync(Transfer());
        var reverse=new TransferStockCommand(Item,B,A,10,"Partial compensating transfer",moved.MovementId,Guid.NewGuid());
        var posted=await App.TransferAsync(reverse);Assert.Equal(moved.MovementId,data.Movements[posted.MovementId].RelatedMovementId);
        Assert.Equal(80,data.Balances[(Item,A)].Quantity);Assert.Equal(20,data.Balances[(Item,B)].Quantity);
        await Assert.ThrowsAsync<RuleException>(()=>App.TransferAsync(reverse with{FromId=A,ToId=B,OperationKey=Guid.NewGuid()}));
        await Assert.ThrowsAsync<RuleException>(()=>App.TransferAsync(Transfer() with{ToId=A}));
    }
    [Fact]public async Task DraftScopeAndCancellationAreOwnerCheckedWhileSubmittedRecordsAreAuditable()
    {
        var open=await App.OpenCountAsync(new(Item,B,Guid.NewGuid()));var count=data.Counts[open.Id];Manager();
        Assert.Empty((await App.CountsAsync(new())).Rows);await Assert.ThrowsAsync<RuleException>(()=>App.CountAsync(count.Id));
        await Assert.ThrowsAsync<RuleException>(()=>App.SubmitCountAsync(new(count.Id,0,"Not owner",count.RowVersion,Guid.NewGuid())));
        actor.Actor=FixedActor.ForRole("WarehouseOperator");await App.SubmitCountAsync(new(count.Id,0,"Counted zero",count.RowVersion,Guid.NewGuid()));
        actor.Actor=FixedActor.ForRole("Auditor");Assert.Single((await App.CountsAsync(new(PendingOnly:true))).Rows);Assert.False((await App.CountAsync(count.Id)).CanReview);
    }
    [Fact]public async Task ProposalReferencesLockCatalogUnitBeforeAnyStockExists()
    {
        await App.SubmitAdjustmentAsync(new(Item,B,1,"Found unit",null,Guid.NewGuid()));var item=data.Items[Item];var catalog=new CatalogService(data,data,actor,data,data);
        await Assert.ThrowsAsync<RuleException>(()=>catalog.SaveItemAsync(new(Item,item.Code,item.Name,item.CategoryId,TrackingType.Quantity,"M",true,item.RowVersion)));
    }
    [Fact]public async Task CrossWarehouseTransferAndDestinationOverflowCannotLeaveSourceDebited()
    {
        const decimal largestWhole=999999999999999m;await Receive(5);await Receive(largestWhole,B);
        await Assert.ThrowsAsync<RuleException>(()=>App.TransferAsync(Transfer(1)));Assert.Equal(5,data.Balances[(Item,A)].Quantity);Assert.Equal(largestWhole,data.Balances[(Item,B)].Quantity);
        var warehouse=new Warehouse("OTHER","Other fixture warehouse",data.UtcNow);data.Add(warehouse);
        var location=new StorageLocation(warehouse.Id,"X","Other warehouse bin",data.UtcNow);data.Add(location);
        await Assert.ThrowsAsync<RuleException>(()=>App.TransferAsync(Transfer(1) with{ToId=location.Id}));Assert.Equal(5,data.Balances[(Item,A)].Quantity);
    }
    [Theory]
    [InlineData("item", "QuantityItemRequired")]
    [InlineData("category", "ActiveCategoryRequired")]
    [InlineData("location", "ActiveLocationRequired")]
    [InlineData("warehouse", "ActiveLocationRequired")]
    public async Task ReceiptIssueAndCountShareEligibilityWithoutPosting(string target, string code)
    {
        var item = data.Items[Item];
        var location = data.Locations[A];
        CatalogMaster master = target switch
        {
            "item" => item,
            "category" => data.Categories[item.CategoryId],
            "location" => location,
            _ => data.Warehouses[location.WarehouseId]
        };
        master.Update(master.Code, master.Name, false, master.RowVersion, data.UtcNow);
        Assert.Equal(code, (await Assert.ThrowsAsync<RuleException>(() => Receive(1))).Code);
        Assert.Equal(code, (await Assert.ThrowsAsync<RuleException>(() => Stock.IssueAsync(
            new(Item, A, 1, null, SyntheticPeople.ProductionId, "Fixture issue", Guid.NewGuid())))).Code);
        Assert.Equal(code, (await Assert.ThrowsAsync<RuleException>(() => App.OpenCountAsync(new(Item, A, Guid.NewGuid())))).Code);
        Assert.Empty(data.Receipts);
        Assert.Empty(data.Movements);
        Assert.Empty(data.Counts);
        Assert.Empty(data.Audit);
        Assert.Empty(data.Balances);
    }

    [Fact]
    public async Task OperationKeyPrecedenceAndTransferReceiptIdentityRemainStable()
    {
        var receipt = new ReceiveStockCommand(Item, A, 0, "Fixture opening", DateOnly.FromDateTime(data.UtcNow.UtcDateTime.AddHours(6)), Guid.Empty);
        Assert.Equal("InvalidOperationKey", (await Assert.ThrowsAsync<RuleException>(() => Stock.ReceiveAsync(receipt))).Code);
        Assert.Equal("InvalidQuantity", (await Assert.ThrowsAsync<RuleException>(() => App.TransferAsync(Transfer(0) with { OperationKey = Guid.Empty }))).Code);
        await Receive(10);
        var command = Transfer(3);
        var result = await App.TransferAsync(command);
        var stored = data.Receipts[(actor.Actor.UserId, "Stock.Transfer.v1", command.OperationKey)];
        Assert.Equal(StockPayload.Hash("transfer-v1", command.ItemId.ToString("D"), command.FromId.ToString("D"), command.ToId.ToString("D"),
            StockPayload.Number(command.Quantity), command.Reason, command.RelatedMovementId?.ToString("D")), stored.Hash);
        Assert.Equal(result, await App.TransferAsync(command));
        Assert.Equal(2, data.Receipts.Count);
    }
}

