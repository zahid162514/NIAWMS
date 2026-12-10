using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;
public sealed class StockServiceTests
{
    private readonly SyntheticWorkspace data=new();
    private readonly FixedActor actor=new("WarehouseOperator");
    private IStockService App=>new StockService(data,new StockPostingService(data,data,data,data,data,data),data,actor,data);
    private Guid Item=>data.Items.Values.Single(x=>x.Code=="HDMI").Id;
    private Guid Bin=>data.Locations.Values.Single(x=>x.Code=="B").Id;
    private ReceiveStockCommand Receipt(decimal quantity=100,Guid? key=null)=>new(Item,Bin,quantity,"Fixture opening",DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6)),key??Guid.NewGuid());
    private IssueStockCommand Issue(decimal quantity=5)=>new(Item,Bin,quantity,data.Employees.Single(x=>x.EmployeeCode==SyntheticPeople.ForRole("Employee").EmployeeCode).Id,null,"Fixture consumption",Guid.NewGuid());
    [Fact]public async Task ReceiptIssueReplayAndLiveBalanceRemainDistinct()
    {
        var command=Receipt();var first=await App.ReceiveAsync(command);var issue=await App.IssueAsync(Issue());
        Assert.Equal(95,issue.NewBalance);Assert.Equal(first,await App.ReceiveAsync(command));
        var detail=await App.MovementAsync(first.MovementId);Assert.Equal(100,detail.Movement.Lines.Single().BalanceAfter);Assert.Equal(95,detail.CurrentBalance);
        Assert.Equal(2,data.Movements.Count);Assert.Equal(2,data.Receipts.Count);Assert.Equal(2,data.Audit.Count);
        Assert.Equal(actor.Actor.UserId,detail.Movement.ActorId);Assert.Equal(95,data.Movements.Values.SelectMany(x=>x.Lines).Sum(x=>x.SignedQuantity));
    }
    [Fact]public async Task ChangedPayloadAndRevokedPostingPermissionCannotReplay()
    {
        var command=Receipt();await App.ReceiveAsync(command);
        Assert.Equal("IdempotencyConflict",(await Assert.ThrowsAsync<RuleException>(()=>App.ReceiveAsync(command with{Quantity=1}))).Code);
        actor.Actor=FixedActor.ForRole("Auditor");
        Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>App.ReceiveAsync(command))).Code);
        Assert.Single(data.Movements);
    }
    [Fact]public async Task CanonicalWhitespaceAndDecimalScaleReplayButActorKeysAreIndependent()
    {
        var command=Receipt(1.000m);var result=await App.ReceiveAsync(command);
        Assert.Equal(result,await App.ReceiveAsync(command with{Quantity=1m,Reference="  Fixture opening  "}));
        actor.Actor=FixedActor.ForRole("WarehouseManager");await App.ReceiveAsync(command);
        Assert.Equal(2,data.Movements.Count);Assert.Equal(2,data.Balances[(Item,Bin)].Quantity);
    }
    [Fact]public async Task SyntheticFailureRestoresStateAndSameKeyCanRetry()
    {
        var command=Receipt();data.FailBeforeCompletion=true;
        await Assert.ThrowsAsync<IOException>(()=>App.ReceiveAsync(command));
        Assert.Empty(data.Balances);Assert.Empty(data.Movements);Assert.Empty(data.Audit);Assert.Empty(data.Receipts);
        data.FailBeforeCompletion=false;await App.ReceiveAsync(command);Assert.Single(data.Movements);
    }
    [Fact]public async Task SerializedAndFractionalWholeItemsNeverPost()
    {
        var command=Receipt(1.5m);
        Assert.Equal("WholeUnitsRequired",(await Assert.ThrowsAsync<RuleException>(()=>App.ReceiveAsync(command))).Code);
        Assert.Equal("QuantityItemRequired",(await Assert.ThrowsAsync<RuleException>(()=>App.ReceiveAsync(command with{ItemId=data.Items.Values.First(x=>x.TrackingType==TrackingType.Serialized).Id,Quantity=1}))).Code);
        Assert.Empty(data.Movements);Assert.Empty(data.Balances);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("SystemAdministrator")][InlineData("Auditor")]
    public async Task OtherRolesCannotPost(string role)
    {
        actor.Actor=FixedActor.ForRole(role);
        await Assert.ThrowsAsync<RuleException>(()=>App.ReceiveAsync(Receipt()));Assert.Empty(data.Receipts);
    }
    [Theory][InlineData(false,true)][InlineData(true,false)]
    public async Task MissingMfaOrEmployeeBlocksPosting(bool mfa,bool employee)
    {
        actor.Actor=actor.Actor with{MfaSatisfied=mfa,EmployeeId=employee?actor.Actor.EmployeeId:null};
        await Assert.ThrowsAsync<RuleException>(()=>App.ReceiveAsync(Receipt()));Assert.Empty(data.Receipts);
    }
    [Fact]public async Task InvalidRecipientsAndInsufficientStockLeaveNoReceipt()
    {
        await App.ReceiveAsync(Receipt(10));var before=data.Audit.Count;
        await Assert.ThrowsAsync<RuleException>(()=>App.IssueAsync(Issue(7) with{RecipientDepartmentId=SyntheticPeople.ProductionId}));
        await Assert.ThrowsAsync<RuleException>(()=>App.IssueAsync(Issue(7) with{RecipientEmployeeId=Guid.NewGuid()}));
        await App.IssueAsync(Issue(7));
        Assert.Equal("InsufficientStock",(await Assert.ThrowsAsync<RuleException>(()=>App.IssueAsync(Issue(7)))).Code);
        Assert.Equal(3,data.Balances[(Item,Bin)].Quantity);Assert.Equal(before+1,data.Audit.Count);Assert.Equal(2,data.Receipts.Count);
    }
    [Fact]public async Task ActiveEmployeeAndDepartmentFactsAreRechecked()
    {
        await App.ReceiveAsync(Receipt());var employee=data.Employees.Single(x=>x.Id==Issue().RecipientEmployeeId);employee.IsActive=false;
        await Assert.ThrowsAsync<RuleException>(()=>App.IssueAsync(Issue()));
        employee.IsActive=true;data.Departments.Single(x=>x.Id==employee.DepartmentId).IsActive=false;
        await Assert.ThrowsAsync<RuleException>(()=>App.IssueAsync(Issue()));Assert.Single(data.Movements);
    }
    [Fact]public async Task StockReferencesLockUnitsAndBlockOccupiedLocationDeactivation()
    {
        await App.ReceiveAsync(Receipt());var catalog=new CatalogService(data,data,actor,data,data);var item=data.Items[Item];var location=data.Locations[Bin];
        Assert.True((await catalog.ItemAsync(Item)).TrackingLocked);
        await Assert.ThrowsAsync<RuleException>(()=>catalog.SaveItemAsync(new(Item,item.Code,item.Name,item.CategoryId,item.TrackingType,"M",true,item.RowVersion)));
        Assert.Equal("LocationHoldsStock",(await Assert.ThrowsAsync<RuleException>(()=>catalog.SaveMasterAsync(new(MasterKind.Location,Bin,location.Code,location.Name,false,location.WarehouseId,location.RowVersion)))).Code);
    }
    [Fact]public async Task ZeroBalancesAreRealRowsAndAuditorCanReadWithoutRecipientLookups()
    {
        await App.ReceiveAsync(Receipt(5));await App.IssueAsync(Issue(5));actor.Actor=FixedActor.ForRole("Auditor");
        Assert.Single((await App.BalancesAsync(new())).Rows);Assert.Empty((await App.BalancesAsync(new(HideZero:true))).Rows);
        var lookups=await App.LookupsAsync();Assert.False(lookups.CanPost);Assert.Empty(lookups.Employees);Assert.Empty(lookups.Departments);
    }
    [Fact]public async Task FractionalUnitAndBusinessDateRulesWork()
    {
        var category=data.Categories.Values.First();var item=new CatalogItem("CABLE-M","Cable length",category.Id,TrackingType.Quantity,"M",data.UtcNow);data.Add(item);
        var first=await App.ReceiveAsync(Receipt(.333m) with{ItemId=item.Id});Assert.Equal(.333m,first.NewBalance);
        await Assert.ThrowsAsync<RuleException>(()=>App.ReceiveAsync(Receipt() with{BusinessDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2))}));
        await Assert.ThrowsAsync<RuleException>(()=>App.ReceiveAsync(Receipt() with{OperationKey=Guid.Empty}));
    }
    [Fact]public void HashHasNoCultureOrSeparatorAmbiguity()
    {
        Assert.Equal("1.5",StockPayload.Number(1.500m));
        Assert.NotEqual(StockPayload.Hash("a|b","c"),StockPayload.Hash("a","b|c"));
        Assert.NotEqual(StockPayload.Hash("issue-v1","a"),StockPayload.Hash("receive-v1","a"));
    }
}

