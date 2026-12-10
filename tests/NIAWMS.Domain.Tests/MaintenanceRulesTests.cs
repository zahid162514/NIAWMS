using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Tests;
public sealed class MaintenanceRulesTests
{
    private static readonly DateTimeOffset Now=DateTimeOffset.UtcNow;
    private static Asset NewAsset()=>new("SYNTH",Guid.NewGuid(),TrackingType.Serialized,"SYNTHETIC","Fixture","Camera",Guid.NewGuid(),AssetCondition.Good,Now);
    [Fact]public void LatestPassedInspectionIsRequiredAndServiceWorkInvalidatesIt()
    {
        var t=new MaintenanceTicket(Guid.NewGuid(),Guid.NewGuid(),"Synthetic defect",null,Now);
        Assert.Throws<RuleException>(()=>t.Close(Guid.NewGuid(),Now));t.Inspect(InspectionOutcome.Failed,Now);Assert.Throws<RuleException>(()=>t.Close(Guid.NewGuid(),Now));
        t.Inspect(InspectionOutcome.Passed,Now);t.Note(Now);Assert.Null(t.LastInspection);Assert.Throws<RuleException>(()=>t.Close(Guid.NewGuid(),Now));
        t.Inspect(InspectionOutcome.Passed,Now);t.Close(Guid.NewGuid(),Now);Assert.Equal(TicketState.Closed,t.State);Assert.NotNull(t.ClosedAtUtc);Assert.Throws<RuleException>(()=>t.Note(Now));Assert.Throws<RuleException>(()=>t.Inspect(InspectionOutcome.Passed,Now));
    }
    [Theory][InlineData(true,false,true)][InlineData(false,true,true)][InlineData(false,false,false)]
    public void ClearanceChecksEveryIndependentBlocker(bool custody,bool fault,bool passed)
    {var a=NewAsset();a.HoldForFault(Now);Assert.Throws<RuleException>(()=>a.ClearForService(custody,fault,passed,AssetCondition.Good,Now));Assert.Equal(ServiceStatus.UnderMaintenance,a.ServiceStatus);}
    [Fact]public void RepairConditionAndServiceDecisionAreExplicitAndTerminalStatesArePreserved()
    {
        var a=NewAsset();a.HoldForFault(Now);a.ClearForService(false,false,true,AssetCondition.Fair,Now);Assert.Equal(ServiceStatus.InService,a.ServiceStatus);Assert.Equal(AssetCondition.Fair,a.Condition);
        a.MarkLost(Now);Assert.Throws<RuleException>(()=>a.ClearForService(false,false,true,AssetCondition.Good,Now));Assert.Throws<RuleException>(()=>a.Retire(Now));a.HoldForFault(Now);Assert.Equal(ServiceStatus.Lost,a.ServiceStatus);
        var b=NewAsset();b.Retire(Now);Assert.Throws<RuleException>(()=>b.SetUnavailable(Now));Assert.Throws<RuleException>(()=>b.MarkLost(Now));
    }
    [Fact]public void ServiceActionsHaveOneAnchorAndImmutableInspectionEvidence()
    {
        var note=ServiceAction.ForTicket(Guid.NewGuid(),Guid.NewGuid(),ServiceActionKind.Note,null,"Synthetic work",Now);Assert.NotNull(note.TicketId);Assert.Null(note.AssetId);Assert.Null(note.Inspection);
        var cleared=ServiceAction.ForAsset(Guid.NewGuid(),Guid.NewGuid(),ServiceActionKind.Cleared,"Synthetic inspection",Now,AssetCondition.Fair);Assert.Null(cleared.TicketId);Assert.Equal(InspectionOutcome.Passed,cleared.Inspection);Assert.Equal(AssetCondition.Fair,cleared.ObservedCondition);
        Assert.Throws<RuleException>(()=>ServiceAction.ForAsset(Guid.NewGuid(),Guid.NewGuid(),ServiceActionKind.Cleared,"Missing condition",Now));
        Assert.Throws<RuleException>(()=>ServiceAction.ForTicket(Guid.NewGuid(),Guid.NewGuid(),ServiceActionKind.FaultClosed,InspectionOutcome.Failed,"Failed",Now));
    }
}
