using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Tests;
public sealed class RequestRulesTests
{
    private static readonly DateTimeOffset Now=new(2026,11,15,0,0,0,TimeSpan.Zero);
    private static EquipmentRequest Draft()=>new(Guid.NewGuid(),Guid.NewGuid(),"Field recording",Now.AddHours(1),Now.AddDays(1),Now);
    [Fact]public void SubmittedFactsAndDepartmentFreezeAndCannotBeEdited()
    {
        var r=Draft();var department=Guid.NewGuid();r.Submit(department,Now);
        Assert.Equal(department,r.DepartmentIdAtSubmission);Assert.Equal(RequestState.Submitted,r.State);
        Assert.Equal("InvalidRequestState",Assert.Throws<RuleException>(()=>r.Edit(Guid.NewGuid(),"Changed",Now,Now.AddDays(2),Now)).Code);
        r.Decide(true,Now);Assert.Equal(RequestState.Approved,r.State);r.Cancel("Plans changed",Now);Assert.Equal(RequestState.Cancelled,r.State);
    }
    [Theory][InlineData(0)][InlineData(-1)]public void ReversedOrEqualIntervalsFail(int hours)
    {Assert.Equal("InvalidRequestDates",Assert.Throws<RuleException>(()=>new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"Purpose",Now,Now.AddHours(hours),Now)).Code);}
    [Fact]public void ExpiredDraftCanBeSavedButCannotSubmitOrBeApproved()
    {
        var r=new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"Past dates",Now.AddDays(-2),Now.AddDays(-1),Now);
        Assert.Equal("RequestExpired",Assert.Throws<RuleException>(()=>r.Submit(Guid.NewGuid(),Now)).Code);
        r=Draft();r.Submit(Guid.NewGuid(),Now);Assert.Equal("RequestExpired",Assert.Throws<RuleException>(()=>r.Decide(true,Now.AddDays(2))).Code);
        r.Decide(false,Now.AddDays(2));Assert.Equal(RequestState.Rejected,r.State);
    }
    [Fact]public void IndependentDecisionAndRejectionReasonAreRequired()
    {
        var r=Draft();r.Submit(Guid.NewGuid(),Now);
        Assert.Equal("SelfApprovalForbidden",Assert.Throws<RuleException>(()=>new ApprovalDecision(r,r.RequesterEmployeeId,Guid.NewGuid(),true,"",Now)).Code);
        Assert.Throws<RuleException>(()=>new ApprovalDecision(r,Guid.NewGuid(),Guid.NewGuid(),false," ",Now));
        Assert.Equal("",new ApprovalDecision(r,Guid.NewGuid(),Guid.NewGuid(),true,"",Now).Reason);
    }
    [Theory][InlineData(false)][InlineData(true)]public void TerminalStatesRejectAllFurtherTransitions(bool reject)
    {
        var r=Draft();r.Submit(Guid.NewGuid(),Now);if(reject)r.Decide(false,Now);else r.Cancel("Stopped",Now);
        Assert.Throws<RuleException>(()=>r.Cancel("Again",Now));Assert.Throws<RuleException>(()=>r.Decide(true,Now));Assert.Throws<RuleException>(()=>r.Submit(Guid.NewGuid(),Now));
    }
    [Fact]public void DatesAreNormalizedToUtcAndVersionIsRequired()
    {
        var r=new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"  Purpose  ",Now.ToOffset(TimeSpan.FromHours(6)),Now.AddDays(1).ToOffset(TimeSpan.FromHours(6)),Now){RowVersion=BitConverter.GetBytes(1L)};
        Assert.Equal(TimeSpan.Zero,r.RequiredFromUtc.Offset);Assert.Equal("Purpose",r.Purpose);r.Expect(r.RowVersion.ToArray());Assert.Throws<RuleException>(()=>r.Expect(BitConverter.GetBytes(2L)));
    }
    [Theory][InlineData("Request",false)][InlineData("Movement",true)][InlineData("Count",true)][InlineData("Adjustment",true)]
    public void OperationResultRequiresItsCorrectBalanceShape(string kind,bool balance)
    {
        var r=new OperationReceipt(Guid.NewGuid(),"Fixture",Guid.NewGuid(),new string('A',64));r.Complete(Guid.NewGuid(),balance?0:null,Now,kind);
        var invalid=new OperationReceipt(Guid.NewGuid(),"Fixture",Guid.NewGuid(),new string('A',64));Assert.Throws<RuleException>(()=>invalid.Complete(Guid.NewGuid(),balance?null:0,Now,kind));
    }
}
