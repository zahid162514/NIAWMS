using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Tests;
public sealed class CustodyRulesTests
{
    private static readonly DateTimeOffset Now=new(2026,11,16,0,0,0,TimeSpan.Zero);
    private static EquipmentRequest Approved()
    {var r=new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"Synthetic use",Now.AddHours(-1),Now.AddDays(1),Now);r.Submit(Guid.NewGuid(),Now);r.Decide(true,Now);return r;}
    private static Asset CreateAsset()=>new("SYNTH-01",Guid.NewGuid(),TrackingType.Serialized,"SYNTHETIC","Fixture","Camera",Guid.NewGuid(),AssetCondition.Good,Now);
    private static AssetCustody Custody()=>new(new Checkout(Approved(),Guid.NewGuid(),AssetCondition.Good,Now)){RowVersion=BitConverter.GetBytes(1L)};
    [Fact]public void CheckoutSnapshotsApprovedFactsAndRequestClosesOnlyAfterReturn()
    {
        var r=Approved();var actor=Guid.NewGuid();var checkout=new Checkout(r,actor,AssetCondition.Fair,Now);var custody=new AssetCustody(checkout){RowVersion=BitConverter.GetBytes(1L)};
        r.Issue(Now);Assert.Equal(RequestState.Issued,r.State);Assert.Equal(r.AssetId,custody.AssetId);Assert.Equal(r.RequesterEmployeeId,custody.EmployeeId);Assert.Equal(r.ExpectedReturnUtc,checkout.DueAtUtc);
        Assert.Throws<RuleException>(()=>r.Cancel("Cannot cancel issued equipment",Now));Assert.Throws<RuleException>(()=>r.Close(Now));
        custody.Close(custody.RowVersion,Now);r.RecordReturn(Now);Assert.Equal(RequestState.Returned,r.State);r.Close(Now);Assert.Equal(RequestState.Closed,r.State);Assert.Equal(Now,r.ReturnedAtUtc);Assert.Equal(Now,r.ClosedAtUtc);
    }
    [Fact]public void StartIsInclusiveAndDueIsExclusive()
    {var r=Approved();Assert.Equal("RequestNotStarted",Assert.Throws<RuleException>(()=>new Checkout(r,Guid.NewGuid(),AssetCondition.Good,r.RequiredFromUtc.AddTicks(-1))).Code);_ = new Checkout(r,Guid.NewGuid(),AssetCondition.Good,r.RequiredFromUtc);Assert.Equal("RequestExpired",Assert.Throws<RuleException>(()=>r.Issue(r.ExpectedReturnUtc)).Code);}
    [Theory][InlineData(AssetCondition.Damaged)][InlineData(AssetCondition.MissingComponents)][InlineData((AssetCondition)99)]
    public void UnsafeIssueConditionCannotBeUsed(AssetCondition condition)
    {Assert.Throws<RuleException>(()=>CreateAsset().RequireCheckout(condition));Assert.Throws<RuleException>(()=>new Checkout(Approved(),Guid.NewGuid(),condition,Now));}
    [Fact]public void PhysicalReceiptAndRealInspectionCannotBeSkipped()
    {
        var c=Custody();Assert.Equal("PhysicalReceiptRequired",Assert.Throws<RuleException>(()=>new ReturnRecord(c,Guid.NewGuid(),Guid.NewGuid(),AssetCondition.Good,"",InspectionOutcome.Passed,"Inspected",false,Now)).Code);
        Assert.Throws<RuleException>(()=>new ReturnRecord(c,Guid.NewGuid(),Guid.NewGuid(),AssetCondition.Good,"",(InspectionOutcome)99,"Inspected",true,Now));
        Assert.Throws<RuleException>(()=>new ReturnRecord(c,Guid.NewGuid(),Guid.NewGuid(),AssetCondition.Good,"",InspectionOutcome.Passed," ",true,Now));
    }
    [Theory][InlineData(AssetCondition.Damaged,"")][InlineData(AssetCondition.MissingComponents,"Battery")][InlineData(AssetCondition.Good,"Battery")]
    public void DamageOrMissingCannotPassInspection(AssetCondition condition,string missing)
    {Assert.Equal("InspectionMismatch",Assert.Throws<RuleException>(()=>new ReturnRecord(Custody(),Guid.NewGuid(),Guid.NewGuid(),condition,missing,InspectionOutcome.Passed,"Synthetic inspection",true,Now)).Code);}
    [Fact]public void MissingComponentsNeedsDescriptionAndFailedHealthyAppearanceStillCreatesFault()
    {
        Assert.Equal("MissingComponentsRequired",Assert.Throws<RuleException>(()=>new ReturnRecord(Custody(),Guid.NewGuid(),Guid.NewGuid(),AssetCondition.MissingComponents,"",InspectionOutcome.Failed,"Incomplete",true,Now)).Code);
        Assert.True(new ReturnRecord(Custody(),Guid.NewGuid(),Guid.NewGuid(),AssetCondition.Good,"",InspectionOutcome.Failed,"Internal fault",true,Now).RequiresFault);
    }
    [Fact]public void ClosedCustodyCannotReopenOrReceiveASecondReturn()
    {var c=Custody();c.Close(c.RowVersion,Now);Assert.Throws<RuleException>(()=>c.Close(c.RowVersion,Now));Assert.Throws<RuleException>(()=>new ReturnRecord(c,Guid.NewGuid(),Guid.NewGuid(),AssetCondition.Good,"",InspectionOutcome.Passed,"Inspected",true,Now));}
    [Theory][InlineData(ServiceStatus.Unavailable)][InlineData(ServiceStatus.UnderMaintenance)][InlineData(ServiceStatus.Lost)][InlineData(ServiceStatus.Retired)]
    public void HealthyReturnPreservesEveryServiceHold(ServiceStatus status)
    {
        var asset=CreateAsset();typeof(Asset).GetProperty(nameof(Asset.ServiceStatus))!.SetValue(asset,status);
        var bin=Guid.NewGuid();asset.RecordPhysicalReturn(AssetCondition.Good,bin,false,false,Now);Assert.Equal(status,asset.ServiceStatus);Assert.Equal(bin,asset.LastStorageLocationId);Assert.Throws<RuleException>(()=>asset.RequireCheckout(AssetCondition.Good));
    }
    [Theory][InlineData(ServiceStatus.InService,ServiceStatus.UnderMaintenance)][InlineData(ServiceStatus.Unavailable,ServiceStatus.UnderMaintenance)][InlineData(ServiceStatus.Lost,ServiceStatus.Lost)][InlineData(ServiceStatus.Retired,ServiceStatus.Retired)]
    public void DamagedReturnHoldsServiceAndPreservesTerminalStatus(ServiceStatus original,ServiceStatus expected)
    {var a=CreateAsset();typeof(Asset).GetProperty(nameof(Asset.ServiceStatus))!.SetValue(a,original);a.RecordPhysicalReturn(AssetCondition.Damaged,Guid.NewGuid(),true,false,Now);Assert.Equal(expected,a.ServiceStatus);}
    [Fact]public void CustodyOperationResultHasNoStockBalance()
    {var receipt=new OperationReceipt(Guid.NewGuid(),"Custody.Checkout.v1",Guid.NewGuid(),new string('A',64));receipt.Complete(Guid.NewGuid(),null,Now,"Custody");Assert.Null(receipt.ResultBalance);Assert.Throws<RuleException>(()=>new OperationReceipt(Guid.NewGuid(),"Custody.Return.v1",Guid.NewGuid(),new string('A',64)).Complete(Guid.NewGuid(),0,Now,"Custody"));}
}
