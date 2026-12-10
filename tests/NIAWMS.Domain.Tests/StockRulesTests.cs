using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Tests;
public sealed class StockRulesTests
{
    [Fact]public void ReceiveIssueAndExhaustionNeverMakeStockNegative()
    {
        var balance=new StockBalance(Guid.NewGuid(),Guid.NewGuid());var now=DateTimeOffset.UtcNow;
        balance.ApplyDelta(100,"EA",now);balance.ApplyDelta(-5,"EA",now);Assert.Equal(95,balance.Quantity);
        var error=Assert.Throws<RuleException>(()=>balance.ApplyDelta(-96,"EA",now));Assert.Equal("InsufficientStock",error.Code);Assert.Equal(95,balance.Quantity);
        balance.ApplyDelta(-95,"EA",now);Assert.Equal(0,balance.Quantity);
    }
    [Theory][InlineData("0")][InlineData("-1")][InlineData("0.0001")][InlineData("1000000000000000")]
    public void InvalidPositiveQuantityIsRejected(string raw)=>Assert.Throws<RuleException>(()=>StockQuantity.Require(decimal.Parse(raw,System.Globalization.CultureInfo.InvariantCulture),"M"));
    [Fact]public void WholeUnitsAndMaximumAreEnforcedWithoutRounding()
    {
        var balance=new StockBalance(Guid.NewGuid(),Guid.NewGuid());
        Assert.Equal("WholeUnitsRequired",Assert.Throws<RuleException>(()=>balance.ApplyDelta(1.5m,"EA",DateTimeOffset.UtcNow)).Code);
        balance.ApplyDelta(StockQuantity.Maximum,"M",DateTimeOffset.UtcNow);
        Assert.Equal("QuantityOutOfRange",Assert.Throws<RuleException>(()=>balance.ApplyDelta(.001m,"M",DateTimeOffset.UtcNow)).Code);
        Assert.Equal(StockQuantity.Maximum,balance.Quantity);
    }
    [Theory][InlineData("M")][InlineData("KG")][InlineData("L")]
    public void FractionalUnitsRetainExactArithmetic(string unit)
    {
        var balance=new StockBalance(Guid.NewGuid(),Guid.NewGuid());
        balance.ApplyDelta(.333m,unit,DateTimeOffset.UtcNow);balance.ApplyDelta(.667m,unit,DateTimeOffset.UtcNow);balance.ApplyDelta(-.001m,unit,DateTimeOffset.UtcNow);
        Assert.Equal(.999m,balance.Quantity);
    }
    [Fact]public void MovementCapturesSignedUnitAndBalanceAndRequiresIssueRecipient()
    {
        var movement=Move(StockMovementType.Issue,-5,Guid.NewGuid(),null);
        var line=Assert.Single(movement.Lines);Assert.Equal(-5,line.SignedQuantity);Assert.Equal(95,line.BalanceAfter);Assert.Equal("EA",line.UnitCode);
        Assert.Throws<RuleException>(()=>Move(StockMovementType.Issue,-5,null,null));
        Assert.Throws<RuleException>(()=>Move(StockMovementType.Issue,-5,Guid.NewGuid(),Guid.NewGuid()));
        Assert.Throws<RuleException>(()=>Move(StockMovementType.Receipt,5,Guid.NewGuid(),null));
        Assert.Throws<RuleException>(()=>Move(StockMovementType.Receipt,-5,null,null));
    }
    [Fact]public void OperationReceiptCompletesOnlyOnce()
    {
        var receipt=new OperationReceipt(Guid.NewGuid(),"Stock.Receive.v1",Guid.NewGuid(),new string('A',64));
        receipt.Complete(Guid.NewGuid(),100,DateTimeOffset.UtcNow);
        Assert.Throws<RuleException>(()=>receipt.Complete(Guid.NewGuid(),1,DateTimeOffset.UtcNow));
        Assert.Throws<RuleException>(()=>new OperationReceipt(Guid.NewGuid(),"Stock.Receive.v1",Guid.Empty,new string('A',64)));
    }
    private static StockMovement Move(StockMovementType type,decimal delta,Guid? employee,Guid? department)=>new(type,Guid.NewGuid(),Guid.NewGuid(),
        DateTimeOffset.UtcNow,new DateOnly(2026,11,15),"Fixture receipt","Fixture consumption",employee,department,Guid.NewGuid(),Guid.NewGuid(),delta,"EA",95);
}

