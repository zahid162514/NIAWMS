using NIAWMS.Application.Common.Transactions;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
using NIAWMS.Application.Inventory;
using NIAWMS.Infrastructure.Persistence;
using NIAWMS.Infrastructure.Inventory;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;

namespace NIAWMS.Web.Tests;
public sealed class StockWorkflowTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory()=>new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static HttpClient Client(WebApplicationFactory<PreviewEntryPoint> f)=>f.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Value(string html,string field)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\""+field+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    private static async Task Role(HttpClient client,string role)
    {
        var html=await client.GetStringAsync("/preview");
        Assert.Equal(HttpStatusCode.Redirect,(await client.PostAsync("/preview/role",new FormUrlEncodedContent(new Dictionary<string,string>{{"role",role},{"__RequestVerificationToken",Value(html,"__RequestVerificationToken")}}))).StatusCode);
    }
    private static Dictionary<string,string> Receipt(SyntheticWorkspace data,Guid key)=>new()
    {
        ["ItemId"]=data.Items.Values.Single(x=>x.Code=="HDMI").Id.ToString(),["LocationId"]=data.Locations.Values.Single(x=>x.Code=="B").Id.ToString(),
        ["Quantity"]="100",["Reference"]="Synthetic opening receipt",["BusinessDate"]=DateTime.UtcNow.AddHours(6).ToString("yyyy-MM-dd"),["OperationKey"]=key.ToString()
    };
    private static async Task<HttpResponseMessage> Post(HttpClient client,string path,Dictionary<string,string> fields)
    {
        var html=await client.GetStringAsync("/preview");var values=new Dictionary<string,string>(fields){["__RequestVerificationToken"]=Value(html,"__RequestVerificationToken")};
        return await client.PostAsync(path,new FormUrlEncodedContent(values));
    }
    [Fact]public async Task BalancePreviewIsReadOnlyExactAndRestrictedToPostingRoles()
    {
        await using var factory=Factory();using var client=Client(factory);await Role(client,"WarehouseOperator");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var fields=Receipt(data,Guid.NewGuid());
        var url="/stock/balance-preview?itemId="+fields["ItemId"]+"&locationId="+fields["LocationId"];
        var response=await client.GetAsync(url);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore==true);
        using(var json=System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {Assert.Equal("0",json.RootElement.GetProperty("balance").GetString());Assert.Equal("EA",json.RootElement.GetProperty("unit").GetString());}
        Assert.Empty(data.Balances);Assert.Empty(data.Movements);Assert.Empty(data.Receipts);
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,"/stock/receive",fields)).StatusCode);
        using(var json=System.Text.Json.JsonDocument.Parse(await client.GetStringAsync(url)))
        {Assert.Equal("100",json.RootElement.GetProperty("balance").GetString());}
        await Role(client,"Auditor");Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(url)).StatusCode);
        await Role(client,"Employee");Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(url)).StatusCode);
    }
    [Fact]public async Task ReceiptIssueAndLostResponseReplayUseRealMvcRoutes()
    {
        await using var factory=Factory();using var client=Client(factory);await Role(client,"WarehouseOperator");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var fields=Receipt(data,Guid.NewGuid());
        var get=await client.GetStringAsync("/stock/receive?itemId="+fields["ItemId"]+"&locationId="+fields["LocationId"]);
        Assert.Contains("Review before posting",get);Assert.Contains("Post receipt",get);Assert.Empty(data.Balances);
        var first=await Post(client,"/stock/receive",fields);Assert.Equal(HttpStatusCode.Redirect,first.StatusCode);
        var issue=new Dictionary<string,string>(fields){["OperationKey"]=Guid.NewGuid().ToString(),["Quantity"]="5",["Reason"]="Synthetic production consumption",["RecipientDepartmentId"]=SyntheticPeople.ProductionId.ToString()};
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,"/stock/issue",issue)).StatusCode);
        var replay=await Post(client,"/stock/receive",fields);Assert.Equal(first.Headers.Location,replay.Headers.Location);Assert.Equal(2,data.Movements.Count);
        var detail=await client.GetStringAsync(first.Headers.Location);Assert.Contains("Balance after this posting",detail);Assert.Contains("100 EA",detail);Assert.Contains("95 EA",detail);
        var balances=await client.GetStringAsync("/stock?term=HDMI");Assert.Contains("HDMI cables",balances);Assert.Contains("95",balances);
        var history=WebUtility.HtmlDecode(await client.GetStringAsync("/stock/movements"));Assert.Contains("+100",history);Assert.Contains("-5",history);
        Assert.Equal(2,data.Receipts.Count);Assert.Equal(2,data.Audit.Count(x=>x.EntityType=="StockMovement"));
    }
    [Fact]public async Task ValidationAndChangedPayloadPreserveTheOperationKeyAndSafeDraft()
    {
        await using var factory=Factory();using var client=Client(factory);await Role(client,"WarehouseOperator");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var key=Guid.NewGuid();var fields=Receipt(data,key);
        fields["Quantity"]="1.5";var invalid=await Post(client,"/stock/receive",fields);
        var html=await invalid.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        Assert.Equal(key.ToString(),Value(html,"OperationKey"));Assert.Contains("whole quantity",html);Assert.Contains("value=\"1.5\"",html);Assert.Empty(data.Receipts);
        fields["Quantity"]="1.0001";html=await (await Post(client,"/stock/receive",fields)).Content.ReadAsStringAsync();
        Assert.Contains("value=\"1.0001\"",html);Assert.Empty(data.Receipts);
        fields["Quantity"]="100";await Post(client,"/stock/receive",fields);fields["Quantity"]="101";
        var conflict=await Post(client,"/stock/receive",fields);Assert.Equal(HttpStatusCode.Conflict,conflict.StatusCode);
        html=await conflict.Content.ReadAsStringAsync();Assert.Equal(key.ToString(),Value(html,"OperationKey"));Assert.Contains("already used with different information",html);Assert.Single(data.Movements);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")]
    public async Task NonWarehouseRolesCannotReadOrForgeStock(string role)
    {
        await using var factory=Factory();using var client=Client(factory);await Role(client,role);
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();
        foreach(var route in new[]{"/stock","/stock/movements","/stock/receive"})Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(route)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(client,"/stock/receive",Receipt(data,Guid.NewGuid()))).StatusCode);Assert.Empty(data.Balances);
    }
    [Fact]public async Task AuditorCanReadButCannotPostAndOperatorNeedsCsrf()
    {
        await using var factory=Factory();using var client=Client(factory);await Role(client,"WarehouseOperator");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var fields=Receipt(data,Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsync("/stock/receive",new FormUrlEncodedContent(fields))).StatusCode);
        await Post(client,"/stock/receive",fields);await Role(client,"Auditor");
        var html=await client.GetStringAsync("/stock");Assert.DoesNotContain(">Receive stock</a>",html);
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(client,"/stock/issue",new(fields){["Quantity"]="1",["Reason"]="Forged",["RecipientDepartmentId"]=SyntheticPeople.ProductionId.ToString()})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/stock/movements/"+data.Movements.Keys.Single())).StatusCode);
    }
    [Fact]public async Task SubmittedActorIsIgnoredAndHistoryIsEncodedAndImmutable()
    {
        await using var factory=Factory();using var client=Client(factory);await Role(client,"WarehouseOperator");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var fields=Receipt(data,Guid.NewGuid());
        fields["ActorId"]=Guid.NewGuid().ToString();fields["Role"]="SystemAdministrator";fields["Reference"]="<script>fixture</script>";
        var posted=await Post(client,"/stock/receive",fields);Assert.Equal(HttpStatusCode.Redirect,posted.StatusCode);
        var movement=data.Movements.Values.Single();Assert.Equal(FixedActor.ForRole("WarehouseOperator").UserId,movement.ActorId);
        var html=await client.GetStringAsync(posted.Headers.Location);Assert.DoesNotContain("<script>fixture</script>",html);Assert.Contains("&lt;script&gt;fixture&lt;/script&gt;",html);
        Assert.NotEqual(HttpStatusCode.OK,(await client.GetAsync("/stock/movements/"+movement.Id+"/edit")).StatusCode);
    }
    [Fact]public async Task RejectedInactiveTargetKeepsExactSubmissionForRetry()
    {
        await using var factory=Factory();using var client=Client(factory);await Role(client,"WarehouseOperator");
        var data=factory.Services.GetRequiredService<SyntheticWorkspace>();var fields=Receipt(data,Guid.NewGuid());fields["ItemId"]=data.Items.Values.First(x=>x.TrackingType==NIAWMS.Domain.Catalog.TrackingType.Serialized).Id.ToString();
        var response=await Post(client,"/stock/receive",fields);var html=await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Equal(fields["OperationKey"],Value(html,"OperationKey"));Assert.Contains("Retry exact submission",html);Assert.Empty(data.Receipts);
    }
    [Fact]public async Task UnconfirmedOutcomeRetainsExactPayloadWithoutQueryingDatabaseAgain()
    {
        await using var factory=Factory().WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddScoped<IStockService,_UnavailableStock>()));
        using var client=Client(factory);await Role(client,"WarehouseOperator");
        var fields=Receipt(factory.Services.GetRequiredService<SyntheticWorkspace>(),Guid.NewGuid());
        var response=await Post(client,"/stock/receive",fields);var html=await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);
        foreach(var field in fields)Assert.Equal(field.Value,Value(html,field.Key));
        Assert.Contains("Retry exact submission",html);Assert.DoesNotContain("Start a new receipt",html);
    }
    [Fact]public void SqlModelIncludesConstraintsVersionsAndNoOperationalFakeProvider()
    {
        using var db=Db();var sql=db.Database.GenerateCreateScript();
        foreach(var name in new[]{"UX_StockBalance_Item_Location","UX_OperationReceipt_Actor_Operation_Key","CK_StockBalance_Nonnegative","CK_Movement_Recipient","CK_MovementLine_Unit","CK_Operation_Result"})Assert.Contains(name,sql);
        Assert.Contains("decimal(18,3)",sql);Assert.Contains("rowversion",sql);
    }
    [Fact]public void FilteredAndPagedStockQueriesTranslateToSqlWithoutConnecting()
    {
        using var db=Db();
        var balances=StockReadQueries.Balances(db,new("HDMI",Guid.NewGuid(),true,2)).ReadPage(2).ToQueryString();
        var movements=StockReadQueries.Movements(db,new(Guid.NewGuid(),Guid.NewGuid(),2)).ReadPage(2).ToQueryString();
        Assert.Contains("ORDER BY",balances);Assert.Contains("OFFSET",balances);Assert.Contains("WHERE",balances);
        Assert.Contains("ORDER BY",movements);Assert.Contains("OFFSET",movements);Assert.Contains("WHERE",movements);
    }
    [Theory]
    [InlineData(1, 25)]
    [InlineData(2, 25)]
    [InlineData(3, 10)]
    [InlineData(10, 25)]
    public void SharedPageWindowPreservesOriginalSequence(int page, int pageSize)
    {
        var query = Enumerable.Range(1, 73).AsQueryable().Where(x => x % 2 != 0).OrderByDescending(x => x);
        Assert.Equal(query.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), query.ReadPage(page, pageSize).ToArray());
        Assert.Equal(query.Skip((page - 1) * 25).Take(25).ToArray(), query.ReadPage(page).ToArray());
    }
    [Fact]
    public void SharedStockLookupAndTargetQueriesTranslateWithoutConnecting()
    {
        using var db = Db();
        var id = Guid.NewGuid();
        var items = StockReadQueries.ActiveQuantityItems(db).OrderBy(i => i.Code)
            .Select(i => new StockChoice(i.Id, i.Code, i.Name, i.UnitCode)).Take(500).ToQueryString();
        var item = StockReadQueries.ActiveQuantityItems(db).Where(i => i.Id == id)
            .Select(i => new StockChoice(i.Id, i.Code, i.Name, i.UnitCode)).ToQueryString();
        var locations = StockReadQueries.ActiveLocations(db).OrderBy(l => l.Code)
            .Select(l => new StockChoice(l.Id, l.Code, l.Name, null)).Take(500).ToQueryString();
        var location = StockReadQueries.ActiveLocations(db).Where(l => l.Id == id)
            .Select(l => new StockChoice(l.Id, l.Code, l.Name, null)).ToQueryString();
        foreach (var sql in new[] { items, item })
        {
            Assert.Contains("CatalogItems", sql);
            Assert.Contains("Categories", sql);
            Assert.Contains("INNER JOIN", sql);
            Assert.Contains("IsActive", sql);
            Assert.Contains("TrackingType", sql);
            Assert.Contains("Quantity", sql);
        }
        foreach (var sql in new[] { locations, location })
        {
            Assert.Contains("StorageLocations", sql);
            Assert.Contains("Warehouses", sql);
            Assert.Contains("INNER JOIN", sql);
            Assert.Contains("IsActive", sql);
        }
        Assert.Contains("ORDER BY", items);
        Assert.Contains("ORDER BY", locations);
        Assert.Contains("TOP", items);
        Assert.Contains("TOP", locations);
        Assert.Contains("WHERE", item);
        Assert.Contains("WHERE", location);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task LedgerAndCompletedOperationCannotBeChangedThroughEitherSaveOverload(bool asynchronous)
    {
        await using var db=Db();var movement=new StockMovement(StockMovementType.Receipt,Guid.NewGuid(),Guid.NewGuid(),DateTimeOffset.UtcNow,new(2026,11,15),"Synthetic","",null,null,Guid.NewGuid(),Guid.NewGuid(),1,"EA",1);
        db.Attach(movement);db.Entry(movement).Property(x=>x.BusinessReference).CurrentValue="Tampered";
        if(asynchronous)Assert.Equal("LedgerIsAppendOnly",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync(false))).Code);
        else Assert.Equal("LedgerIsAppendOnly",Assert.Throws<RuleException>(()=>db.SaveChanges(false)).Code);
        db.ChangeTracker.Clear();var receipt=new OperationReceipt(Guid.NewGuid(),"Stock.Receive.v1",Guid.NewGuid(),new string('A',64));receipt.Complete(movement.Id,1,DateTimeOffset.UtcNow);
        db.Attach(receipt);db.Entry(receipt).Property(x=>x.PayloadHash).CurrentValue=new string('B',64);
        await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync());
    }
    private static NiawmsDbContext Db()=>new(new DbContextOptionsBuilder<NiawmsDbContext>().UseSqlServer("Server=invalid;Database=ModelOnly;Integrated Security=true").Options);
}
public sealed class _UnavailableStock:IStockService
{
    public Task<PostedOperation> ReceiveAsync(ReceiveStockCommand command)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<PostedOperation> IssueAsync(IssueStockCommand command)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<NIAWMS.Application.Common.Pagination.Page<StockRow>> BalancesAsync(StockSearch search)=>throw new InvalidOperationException("No follow-up database query is allowed.");
    public Task<NIAWMS.Application.Common.Pagination.Page<MovementRow>> MovementsAsync(MovementSearch search)=>throw new InvalidOperationException();
    public Task<MovementDetails> MovementAsync(Guid id)=>throw new InvalidOperationException();
    public Task<StockLookups> LookupsAsync(bool forPosting=false)=>throw new InvalidOperationException("No follow-up database query is allowed.");
    public Task<StockTarget> TargetAsync(Guid itemId,Guid locationId)=>throw new InvalidOperationException();
}
