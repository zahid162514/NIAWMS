using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;
public sealed class CustodyServiceTests
{
    private readonly SyntheticWorkspace d=new();private readonly FixedActor actor=new("WarehouseOperator");private readonly CustodyClock clock=new();
    private ICustodyService App=>new CustodyService(d,d,d,d,new ReturnFaultOperations(d,d,clock),d,actor,d,clock);
    private EquipmentRequest Approved(Guid? asset=null,string requester="Employee")
    {
        var employee=d.Employees.Single(e=>e.Id==FixedActor.ForRole(requester).EmployeeId);
        var r=new EquipmentRequest(employee.Id,asset??d.Assets.Values.First().Id,"Synthetic approved recording",clock.UtcNow.AddHours(-1),clock.UtcNow.AddDays(1),clock.UtcNow){RowVersion=BitConverter.GetBytes(1L)};
        r.Submit(employee.DepartmentId,clock.UtcNow);r.Decide(true,clock.UtcNow);d.Add(r);return r;
    }
    private CheckoutAssetCommand Issue(EquipmentRequest r)=>new(r.Id,r.AssetId,AssetCondition.Good,r.RowVersion.ToArray(),d.Assets[r.AssetId].RowVersion.ToArray(),Guid.NewGuid());
    private async Task<ReturnAssetCommand> Return(Guid id)
    {
        var detail=await App.DetailsAsync(id);return new(id,detail.Custody.AssetId,d.Locations.Values.First().Id,AssetCondition.Good,"",InspectionOutcome.Passed,"Synthetic healthy inspection",true,
            detail.Custody.RowVersion.ToArray(),detail.AssetVersion.ToArray(),detail.RequestVersion.ToArray(),Guid.NewGuid());
    }
    [Fact]public async Task FullCheckoutAndReturnHaveOneStableResultAndNoQuantityEffects()
    {
        var r=Approved();var assetVersion=d.Assets[r.AssetId].RowVersion.ToArray();var command=Issue(r);var issued=await App.CheckoutAsync(command);Assert.Equal(issued,await App.CheckoutAsync(command));Assert.Null(issued.Balance);Assert.Equal("Custody",issued.Kind);
        Assert.Equal(RequestState.Issued,d.Requests[r.Id].State);Assert.Single(d.Custodies);Assert.Single(d.Checkouts);Assert.NotEqual(assetVersion,d.Assets[r.AssetId].RowVersion);
        var returned=await Return(issued.Id);var first=await App.ReturnAsync(returned);Assert.Equal(first,await App.ReturnAsync(returned));Assert.Equal(issued.Id,first.Id);Assert.Equal(RequestState.Closed,d.Requests[r.Id].State);
        Assert.NotNull(d.Custodies[first.Id].ClosedAtUtc);Assert.Single(d.Returns);Assert.Empty(d.Tickets);Assert.Empty(d.Movements);Assert.Empty(d.Balances);
        Assert.Contains(d.Audit,a=>a.Action=="RequestReturned");Assert.Contains(d.Audit,a=>a.Action=="RequestClosed");Assert.Equal(5,d.Audit.Count);
        await Assert.ThrowsAsync<RuleException>(()=>App.ReturnAsync(returned with{OperationKey=Guid.NewGuid()}));Assert.Single(d.Returns);
        Assert.Equal("IdempotencyConflict",(await Assert.ThrowsAsync<RuleException>(()=>App.ReturnAsync(returned with{InspectionNotes="Changed intent"}))).Code);
    }
    [Fact]public async Task TwoApprovedRequestsCannotCreateTwoOpenCustodians()
    {
        var one=Approved();var two=Approved();var a=Issue(one);var b=Issue(two);var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Compete(CheckoutAssetCommand c){await start.Task;try{await App.CheckoutAsync(c);return true;}catch(RuleException e)when(e.Code is "Conflict" or "AssetAlreadyIssued"){return false;}}
        var first=Task.Run(()=>Compete(a));var second=Task.Run(()=>Compete(b));start.SetResult();Assert.Single(await Task.WhenAll(first,second),x=>x);
        Assert.Single(d.Custodies);Assert.Single(d.Checkouts);Assert.Single(d.Requests.Values,r=>r.State==RequestState.Issued);Assert.Single(d.Requests.Values,r=>r.State==RequestState.Approved);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("Auditor")][InlineData("SystemAdministrator")]
    public async Task NonWarehouseRolesCannotIssueOrReturn(string role)
    {
        var r=Approved();var issue=Issue(r);var issued=await App.CheckoutAsync(issue);var receive=await Return(issued.Id);actor.Actor=FixedActor.ForRole(role);
        Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.CheckoutAsync(issue))).Code);Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.ReturnAsync(receive))).Code);Assert.Empty(d.Returns);
    }
    [Fact]public async Task MfaAndActiveEmployeeAreRequiredBeforeAnyMutation()
    {
        var r=Approved();actor.Actor=actor.Actor with{MfaSatisfied=false};Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.CheckoutAsync(Issue(r)))).Code);
        actor.Actor=FixedActor.ForRole("WarehouseOperator");d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId).IsActive=false;await Assert.ThrowsAsync<RuleException>(()=>App.CheckoutAsync(Issue(r)));Assert.Empty(d.Custodies);Assert.Empty(d.Receipts);
    }
    [Theory][InlineData("wrongAsset")][InlineData("inactiveRequester")][InlineData("movedRequester")][InlineData("notStarted")][InlineData("expired")][InlineData("inactiveAsset")][InlineData("inactiveItem")][InlineData("inactiveCategory")][InlineData("inactiveLocation")][InlineData("inactiveWarehouse")][InlineData("openFault")]
    public async Task InvalidEligibilityNeverIssuesOrReserves(string fault)
    {
        var r=Approved();var c=Issue(r);var a=d.Assets[r.AssetId];
        switch(fault)
        {
            case "wrongAsset":c=c with{ScannedAssetId=d.Assets.Keys.First(id=>id!=r.AssetId)};break;
            case "inactiveRequester":d.Employees.Single(e=>e.Id==r.RequesterEmployeeId).IsActive=false;break;
            case "movedRequester":d.Employees.Single(e=>e.Id==r.RequesterEmployeeId).DepartmentId=SyntheticPeople.ItId;break;
            case "notStarted":clock.Time=r.RequiredFromUtc.AddSeconds(-1);break;
            case "expired":clock.Time=r.ExpectedReturnUtc;break;
            case "inactiveAsset":a.Deactivate(a.RowVersion,clock.UtcNow);break;
            case "inactiveItem":var item=d.Items[a.CatalogItemId];item.Update(item.Code,item.Name,false,item.RowVersion,clock.UtcNow);break;
            case "inactiveCategory":var cat=d.Categories[d.Items[a.CatalogItemId].CategoryId];cat.Update(cat.Code,cat.Name,false,cat.RowVersion,clock.UtcNow);break;
            case "inactiveLocation":var location=d.Locations[a.LastStorageLocationId];location.Update(location.Code,location.Name,false,location.RowVersion,clock.UtcNow);break;
            case "inactiveWarehouse":var warehouse=d.Warehouses[d.Locations[a.LastStorageLocationId].WarehouseId];warehouse.Update(warehouse.Code,warehouse.Name,false,warehouse.RowVersion,clock.UtcNow);break;
            case "openFault":d.Add(new MaintenanceTicket(a.Id,actor.Actor.UserId,"Synthetic open fault",null,clock.UtcNow));break;
        }
        await Assert.ThrowsAsync<RuleException>(()=>App.CheckoutAsync(c));Assert.Empty(d.Custodies);Assert.Empty(d.Checkouts);Assert.Empty(d.Receipts);Assert.Equal(RequestState.Approved,d.Requests[r.Id].State);
    }
    [Theory][InlineData(AssetCondition.Damaged,"")][InlineData(AssetCondition.MissingComponents,"Battery and cable")][InlineData(AssetCondition.Good,"")]
    public async Task FailedInspectionClosesCustodyAndCreatesExactlyOneFault(AssetCondition condition,string missing)
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));var command=(await Return(issued.Id)) with{ConditionIn=condition,MissingComponents=missing,Inspection=InspectionOutcome.Failed,InspectionNotes="Synthetic failed inspection"};
        await App.ReturnAsync(command);await App.ReturnAsync(command);Assert.Single(d.Returns);var ticket=Assert.Single(d.Tickets.Values);Assert.Single(d.ServiceActions);Assert.Equal(d.Returns.Values.Single().Id,ticket.SourceReturnId);Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[r.AssetId].ServiceStatus);Assert.NotNull(d.Custodies[issued.Id].ClosedAtUtc);
        var next=Approved(r.AssetId);await Assert.ThrowsAsync<RuleException>(()=>App.CheckoutAsync(Issue(next)));Assert.Equal(RequestState.Approved,d.Requests[next.Id].State);
    }
    [Fact]public async Task FaultInsertFailureRestoresTheEntireReturnAndSameKeyCanRetry()
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));var before=d.Assets[r.AssetId].RowVersion.ToArray();var command=(await Return(issued.Id)) with{ConditionIn=AssetCondition.Damaged,Inspection=InspectionOutcome.Failed};var audits=d.Audit.Count;var receipts=d.Receipts.Count;
        d.FailFaultStaging=true;await Assert.ThrowsAsync<IOException>(()=>App.ReturnAsync(command));Assert.Null(d.Custodies[issued.Id].ClosedAtUtc);Assert.Equal(RequestState.Issued,d.Requests[r.Id].State);Assert.Empty(d.Returns);Assert.Empty(d.Tickets);Assert.Empty(d.ServiceActions);Assert.Equal(before,d.Assets[r.AssetId].RowVersion);Assert.Equal(audits,d.Audit.Count);Assert.Equal(receipts,d.Receipts.Count);
        d.FailFaultStaging=false;await App.ReturnAsync(command);Assert.Single(d.Returns);Assert.Single(d.Tickets);
    }
    [Fact]public async Task FailureBeforeCheckoutCompletionRestoresRequestAssetHistoryAndReceipt()
    {
        var r=Approved();var command=Issue(r);var version=d.Assets[r.AssetId].RowVersion.ToArray();d.FailBeforeCompletion=true;
        await Assert.ThrowsAsync<IOException>(()=>App.CheckoutAsync(command));Assert.Empty(d.Custodies);Assert.Empty(d.Checkouts);Assert.Empty(d.Audit);Assert.Empty(d.Receipts);Assert.Equal(version,d.Assets[r.AssetId].RowVersion);Assert.Equal(RequestState.Approved,d.Requests[r.Id].State);
        d.FailBeforeCompletion=false;await App.CheckoutAsync(command);Assert.Single(d.Custodies);
    }
    [Theory][InlineData(ServiceStatus.Unavailable)][InlineData(ServiceStatus.UnderMaintenance)][InlineData(ServiceStatus.Lost)][InlineData(ServiceStatus.Retired)]
    public async Task HealthyReturnDoesNotReactivateHeldOrExceptionalEquipment(ServiceStatus status)
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));typeof(Asset).GetProperty(nameof(Asset.ServiceStatus))!.SetValue(d.Assets[r.AssetId],status);
        await App.ReturnAsync(await Return(issued.Id));Assert.Equal(status,d.Assets[r.AssetId].ServiceStatus);Assert.NotNull(d.Custodies[issued.Id].ClosedAtUtc);Assert.Empty(d.Tickets);
    }
    [Fact]public async Task WrongScannedAssetMissingInspectionFalseReceiptAndInactiveBinLeaveCustodyOpen()
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));var c=await Return(issued.Id);
        foreach(var invalid in new[]{c with{ScannedAssetId=d.Assets.Keys.First(id=>id!=r.AssetId)},c with{PhysicalReceived=false},c with{InspectionNotes=""},c with{Inspection=(InspectionOutcome)99},c with{ConditionIn=AssetCondition.MissingComponents,Inspection=InspectionOutcome.Failed}})
            await Assert.ThrowsAsync<RuleException>(()=>App.ReturnAsync(invalid));
        var bin=d.Locations[c.ReceivingLocationId];bin.Update(bin.Code,bin.Name,false,bin.RowVersion,clock.UtcNow);await Assert.ThrowsAsync<RuleException>(()=>App.ReturnAsync(c));Assert.Empty(d.Returns);Assert.Null(d.Custodies[issued.Id].ClosedAtUtc);
    }
    [Fact]public async Task OwnDepartmentAndAuditorScopesApplyBeforeDetailAndTagResolution()
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));actor.Actor=FixedActor.ForRole("Employee");Assert.Single((await App.ListAsync(new())).Rows);Assert.Equal(issued.Id,(await App.LookupAsync(d.Assets[r.AssetId].AssetTag)).CustodyId);
        actor.Actor=FixedActor.ForRole("DepartmentManager");Assert.Single((await App.ListAsync(new())).Rows);d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId).DepartmentId=SyntheticPeople.ItId;
        Assert.Empty((await App.ListAsync(new())).Rows);Assert.Equal("NotFound",(await Assert.ThrowsAsync<RuleException>(()=>App.DetailsAsync(issued.Id))).Code);await Assert.ThrowsAsync<RuleException>(()=>App.LookupAsync(d.Assets[r.AssetId].AssetTag));
        actor.Actor=FixedActor.ForRole("Auditor");Assert.Single((await App.ListAsync(new())).Rows);Assert.False((await App.DetailsAsync(issued.Id)).CanReturn);
    }
    [Fact]public async Task InactiveOrMovedCustodianCanStillPhysicallyReturnThroughWarehouseOperator()
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));var e=d.Employees.Single(e=>e.Id==r.RequesterEmployeeId);e.IsActive=false;e.DepartmentId=SyntheticPeople.ItId;
        await App.ReturnAsync(await Return(issued.Id));Assert.NotNull(d.Custodies[issued.Id].ClosedAtUtc);Assert.Equal(SyntheticPeople.ProductionId,d.Custodies[issued.Id].DepartmentIdAtIssue);
    }
    [Fact]public async Task CancelAndCheckoutUseTheSameRequestVersionAndHaveOneFixtureWinner()
    {
        var r=Approved();var checkout=Issue(r);var requestService=new RequestService(d,new FixedActor("Employee"),d,d,clock);var cancel=new RequestActionCommand(r.Id,r.RowVersion.ToArray(),Guid.NewGuid(),"Changed plans");
        async Task<bool> Attempt(Func<Task<NIAWMS.Application.Common.Transactions.OperationResult>> work){try{await work();return true;}catch(RuleException){return false;}}
        var results=await Task.WhenAll(Attempt(()=>App.CheckoutAsync(checkout)),Attempt(()=>requestService.CancelAsync(cancel)));Assert.Single(results,x=>x);Assert.Equal(d.Requests[r.Id].State==RequestState.Issued?1:0,d.Custodies.Count);
    }
    [Fact]public async Task LookupIsReadOnlyArchiveIsBlockedDuringCustodyAndCustodianFieldsStayScoped()
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));var audits=d.Audit.Count;var version=d.Assets[r.AssetId].RowVersion.ToArray();await App.LookupAsync(d.Assets[r.AssetId].AssetTag);await App.LookupAsync(d.Assets[r.AssetId].AssetTag);Assert.Equal(audits,d.Audit.Count);Assert.Equal(version,d.Assets[r.AssetId].RowVersion);
        var catalog=new CatalogService(d,d,actor,d,clock);Assert.Equal("AssetHasOpenOperations",(await Assert.ThrowsAsync<RuleException>(()=>catalog.DeactivateAssetAsync(r.AssetId,version,"Cannot archive issued"))).Code);
        actor.Actor=FixedActor.ForRole("WarehouseManager");var privateRequest=Approved(d.Assets.Values.Last().Id,"WarehouseManager");var other=await App.CheckoutAsync(Issue(privateRequest));actor.Actor=FixedActor.ForRole("Employee");
        var data=await catalog.AssetAsync(privateRequest.AssetId);Assert.True(data.Use!.HasOpenCustody);Assert.Null(data.Use.CustodyId);Assert.Null(data.Use.Custodian);Assert.Null(data.Use.DueUtc);
    }
    [Fact]public async Task OverdueFilterUsesOnlyOpenCustodyAndReturnChangesAssetVersionWithFrozenClock()
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));var before=d.Assets[r.AssetId].RowVersion.ToArray();clock.Time=r.ExpectedReturnUtc.AddHours(1);Assert.Single((await App.ListAsync(new(OverdueOnly:true))).Rows);
        await App.ReturnAsync(await Return(issued.Id));Assert.Empty((await App.ListAsync(new(IncludeReturned:true,OverdueOnly:true))).Rows);Assert.NotEqual(before,d.Assets[r.AssetId].RowVersion);
    }
    [Fact]public async Task AServiceChangeMakesOldReturnStaleWithoutErasingCustody()
    {
        var r=Approved();var issued=await App.CheckoutAsync(Issue(r));var stale=await Return(issued.Id);var asset=d.Assets[r.AssetId];asset.HoldForFault(clock.UtcNow);d.Touch(asset,asset.RowVersion);
        d.Add(new MaintenanceTicket(asset.Id,actor.Actor.UserId,"Synthetic fault reported while issued",null,clock.UtcNow));
        Assert.Equal("Conflict",(await Assert.ThrowsAsync<RuleException>(()=>App.ReturnAsync(stale))).Code);Assert.Null(d.Custodies[issued.Id].ClosedAtUtc);Assert.Empty(d.Returns);
        await App.ReturnAsync(await Return(issued.Id));Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[r.AssetId].ServiceStatus);Assert.Single(d.Tickets);Assert.NotNull(d.Custodies[issued.Id].ClosedAtUtc);
    }
    [Fact]public async Task BasicAssetCustodyContextUsesLiveManagerDepartmentRatherThanAnOldActorSnapshot()
    {
        var r=Approved();await App.CheckoutAsync(Issue(r));actor.Actor=FixedActor.ForRole("DepartmentManager");var catalog=new CatalogService(d,d,actor,d,clock);
        Assert.NotNull((await catalog.AssetAsync(r.AssetId)).Use!.CustodyId);
        d.Employees.Single(e=>e.Id==actor.Actor.EmployeeId).DepartmentId=SyntheticPeople.ItId;
        var data=await catalog.AssetAsync(r.AssetId);Assert.Null(data.Use!.CustodyId);Assert.Null(data.Use.Custodian);Assert.Null(data.Use.DueUtc);Assert.True(data.Use.HasOpenCustody);
    }
}
public sealed class CustodyClock:IClock {public DateTimeOffset Time {get;set;}=DateTimeOffset.UtcNow;public DateTimeOffset UtcNow=>Time;}
