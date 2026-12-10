using NIAWMS.Application.Requests;

using NIAWMS.Application.Identity;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;
public sealed class RequestServiceTests
{
    private readonly SyntheticWorkspace d=new();private readonly FixedActor actor=new("Employee");
    private IRequestService App=>new RequestService(d,actor,d,d,d);
    private SaveDraftCommand Draft()=>new(null,d.Assets.Values.First().Id,"Synthetic field recording",d.UtcNow.AddHours(1),d.UtcNow.AddDays(1),[],Guid.NewGuid());
    private RequestActionCommand Action(EquipmentRequest r,bool approve=false,string reason="")=>new(r.Id,r.RowVersion.ToArray(),Guid.NewGuid(),reason,approve);
    private async Task<EquipmentRequest> Submitted()
    {var saved=await App.SaveAsync(Draft());var r=d.Requests[saved.Id];await App.SubmitAsync(Action(r));return d.Requests[saved.Id];}
    private void Role(string role)=>actor.Actor=FixedActor.ForRole(role);
    [Fact]public async Task FullWorkflowReplaysAndNeverReservesOrChangesStock()
    {
        var draft=Draft();var first=await App.SaveAsync(draft);Assert.Equal(first,await App.SaveAsync(draft));Assert.Null(first.Balance);Assert.Single(d.Requests);
        var r=d.Requests[first.Id];var submit=Action(r);await App.SubmitAsync(submit);await App.SubmitAsync(submit);
        Role("DepartmentManager");Assert.Single((await App.ListAsync(new(Queue:true))).Rows);var approve=Action(r,true);
        var result=await App.DecideAsync(approve);Assert.Equal(result,await App.DecideAsync(approve));Assert.Single(d.Decisions);Assert.Equal(RequestState.Approved,r.State);
        Assert.Empty(d.Balances);Assert.Empty(d.Movements);Assert.Equal(3,d.Audit.Count);Assert.True(d.Assets[r.AssetId].IsActive);
        Assert.Equal("IdempotencyConflict",(await Assert.ThrowsAsync<RuleException>(()=>App.DecideAsync(approve with{Reason="Changed"}))).Code);
        await Assert.ThrowsAsync<RuleException>(()=>App.DecideAsync(approve with{OperationKey=Guid.NewGuid()}));
    }
    [Fact]public async Task IndependentScopeRejectsSelfEvenWithAllPermissions()
    {
        Role("DepartmentManager");var r=await Submitted();var permissions=actor.Actor.Permissions.ToHashSet();permissions.UnionWith(RequestPermissions.ForRoles(["WarehouseManager","Employee"]));actor.Actor=actor.Actor with{Permissions=permissions};
        Assert.Equal("SelfApprovalForbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.DecideAsync(Action(r,true)))).Code);Assert.Empty(d.Decisions);Assert.Empty((await App.ListAsync(new(Queue:true))).Rows);
    }
    [Fact]public async Task ScopeAppliesToListsDetailsAndCommandsBeforePrivateFacts()
    {
        var created=await App.SaveAsync(Draft());var r=d.Requests[created.Id];Role("DepartmentManager");
        Assert.Empty((await App.ListAsync(new(Mine:false))).Rows);Assert.Equal("NotFound",(await Assert.ThrowsAsync<RuleException>(()=>App.DetailsAsync(r.Id))).Code);
        Role("Employee");await App.SubmitAsync(Action(r));Role("DepartmentManager");
        var manager=d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId);manager.DepartmentId=SyntheticPeople.ItId;
        Assert.Empty((await App.ListAsync(new(Mine:false))).Rows);Assert.Equal("NotFound",(await Assert.ThrowsAsync<RuleException>(()=>App.DecideAsync(Action(r,true)))).Code);
        Role("WarehouseManager");Assert.Single((await App.ListAsync(new(Mine:false))).Rows);Assert.False((await App.DetailsAsync(r.Id)).CanDecide);
        Assert.Equal("NotFound",(await Assert.ThrowsAsync<RuleException>(()=>App.CancelAsync(Action(r,reason:"Not owner")))).Code);
        Role("Auditor");Assert.Single((await App.ListAsync(new(Mine:false))).Rows);Assert.False((await App.DetailsAsync(r.Id)).CanCancel);
    }
    [Theory][InlineData("WarehouseManager")][InlineData("WarehouseOperator")][InlineData("Employee")][InlineData("Auditor")][InlineData("SystemAdministrator")]
    public async Task OtherRolesHaveNoDecisionAuthority(string role)
    {var r=await Submitted();Role(role);Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.DecideAsync(Action(r,true)))).Code);Assert.Empty(d.Decisions);}
    [Fact]public async Task MissingMfaOrInactivePersonAndDepartmentFailClosed()
    {
        var r=await Submitted();Role("DepartmentManager");actor.Actor=actor.Actor with{MfaSatisfied=false};Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.DecideAsync(Action(r,true)))).Code);
        Role("Employee");d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId).IsActive=false;await Assert.ThrowsAsync<RuleException>(()=>App.SaveAsync(Draft()));
        d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId).IsActive=true;d.Departments.Single(e=>e.Id==SyntheticPeople.ProductionId).IsActive=false;await Assert.ThrowsAsync<RuleException>(()=>App.DetailsAsync(r.Id));
    }
    [Fact]public async Task SubmissionUsesLiveDepartmentAndHistoryDoesNotMoveWithRequester()
    {
        var saved=await App.SaveAsync(Draft());var r=d.Requests[saved.Id];var employee=d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId);
        employee.DepartmentId=SyntheticPeople.ItId;await App.SubmitAsync(Action(r));Assert.Equal(SyntheticPeople.ItId,r.DepartmentIdAtSubmission);
        employee.DepartmentId=SyntheticPeople.ProductionId;Assert.Equal(SyntheticPeople.ItId,(await App.DetailsAsync(r.Id)).Request.DepartmentIdAtSubmission);
        Role("DepartmentManager");Assert.Empty((await App.ListAsync(new(Mine:false))).Rows);
    }
    [Fact]public async Task DraftEditAndSubmittedMutationAreVersionAndOwnerProtected()
    {
        var draft=Draft();var saved=await App.SaveAsync(draft);var r=d.Requests[saved.Id];var stale=r.RowVersion.ToArray();
        await App.SaveAsync(draft with{Id=r.Id,Version=stale,Purpose="New purpose",OperationKey=Guid.NewGuid()});
        await Assert.ThrowsAsync<RuleException>(()=>App.SaveAsync(draft with{Id=r.Id,Version=stale,OperationKey=Guid.NewGuid()}));
        r=d.Requests[r.Id];await App.SubmitAsync(Action(r));await Assert.ThrowsAsync<RuleException>(()=>App.SaveAsync(draft with{Id=r.Id,Version=r.RowVersion,OperationKey=Guid.NewGuid()}));
        Assert.Equal("New purpose",d.Requests[r.Id].Purpose);Role("WarehouseOperator");await Assert.ThrowsAsync<RuleException>(()=>App.SaveAsync(draft with{Id=r.Id,Version=r.RowVersion,OperationKey=Guid.NewGuid()}));
    }
    [Fact]public async Task FailureRestoresStateDecisionAuditAndReceiptThenSameKeyCanComplete()
    {
        var r=await Submitted();Role("DepartmentManager");var command=Action(r,true);var receipts=d.Receipts.Count;var audits=d.Audit.Count;d.FailBeforeCompletion=true;
        await Assert.ThrowsAsync<IOException>(()=>App.DecideAsync(command));Assert.Equal(RequestState.Submitted,d.Requests[r.Id].State);Assert.Empty(d.Decisions);Assert.Equal(audits,d.Audit.Count);Assert.Equal(receipts,d.Receipts.Count);
        d.FailBeforeCompletion=false;await App.DecideAsync(command);Assert.Equal(RequestState.Approved,d.Requests[r.Id].State);Assert.Single(d.Decisions);
    }
    [Fact]public async Task ApprovalCancelCompetitionHasOneFixtureWinnerAndNoMixedState()
    {
        var r=await Submitted();var manager=new RequestService(d,new FixedActor("DepartmentManager"),d,d,d);var employee=App;var approve=Action(r,true);var cancel=Action(r,reason:"Change of plan");
        async Task<bool> Attempt(Func<Task<NIAWMS.Application.Common.Transactions.OperationResult>> work){try{await work();return true;}catch(RuleException){return false;}}
        var results=await Task.WhenAll(Attempt(()=>manager.DecideAsync(approve)),Attempt(()=>employee.CancelAsync(cancel)));
        Assert.Single(results,x=>x);var final=d.Requests[r.Id];Assert.Equal(final.State==RequestState.Approved?1:0,d.Decisions.Count);
    }
    [Fact]public async Task CancelledDraftRemainsPrivateAndApprovedRequesterCanCancelWithoutRemovingDecision()
    {
        var saved=await App.SaveAsync(Draft());var draft=d.Requests[saved.Id];await App.CancelAsync(Action(draft,reason:"Abandoned"));Role("Auditor");Assert.Empty((await App.ListAsync(new(Mine:false))).Rows);
        Role("Employee");var r=await Submitted();Role("DepartmentManager");await App.DecideAsync(Action(r,true));Role("Employee");await App.CancelAsync(Action(r,reason:"Plans changed"));Assert.Single(d.Decisions);Assert.Equal(RequestState.Cancelled,r.State);
    }
    [Fact]public async Task MultipleRequestsCanBeApprovedForTheSameAsset()
    {var one=await Submitted();var two=await Submitted();Assert.Equal(one.AssetId,two.AssetId);Role("DepartmentManager");await App.DecideAsync(Action(one,true));await App.DecideAsync(Action(two,true));Assert.Equal(2,d.Decisions.Count);Assert.Empty(d.Movements);}
}
