using NIAWMS.Application.Common.Transactions;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Inventory;
using NIAWMS.Infrastructure.Persistence;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;
namespace NIAWMS.Web.Tests;
public sealed class StockReviewWorkflowTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory()=>new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static HttpClient Client(WebApplicationFactory<PreviewEntryPoint> f)=>f.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Value(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\""+name+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    private static async Task Role(HttpClient client,string role)
    {
        var html=await client.GetStringAsync("/preview");
        Assert.Equal(HttpStatusCode.Redirect,(await client.PostAsync("/preview/role",new FormUrlEncodedContent(new Dictionary<string,string>{{"role",role},{"__RequestVerificationToken",Value(html,"__RequestVerificationToken")}}))).StatusCode);
    }
    private static async Task<HttpResponseMessage> Post(HttpClient c,string path,params(string,string)[] fields)
    {
        var html=await c.GetStringAsync("/preview");
        return await c.PostAsync(path,new FormUrlEncodedContent(fields.Select(x=>new KeyValuePair<string,string>(x.Item1,x.Item2)).Append(new("__RequestVerificationToken",Value(html,"__RequestVerificationToken")))));
    }
    private static Guid Item(SyntheticWorkspace d)=>d.Items.Values.Single(x=>x.Code=="HDMI").Id;
    private static Guid Bin(SyntheticWorkspace d,string code)=>d.Locations.Values.Single(x=>x.Code==code).Id;
    private static async Task Receive(HttpClient client,SyntheticWorkspace d,decimal quantity=100)
    {
        var r=await Post(client,"/stock/receive",("ItemId",Item(d).ToString()),("LocationId",Bin(d,"A").ToString()),("Quantity",quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Reference","Synthetic receipt"),("BusinessDate",DateTime.UtcNow.AddHours(6).ToString("yyyy-MM-dd")),("OperationKey",Guid.NewGuid().ToString()));Assert.Equal(HttpStatusCode.Redirect,r.StatusCode);
    }
    [Fact]public async Task TransferCountAndIndependentReviewWorkThroughRealRoutes()
    {
        await using var f=Factory();using var client=Client(f);await Role(client,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();await Receive(client,d);
        var key=Guid.NewGuid().ToString();
        var transfer=await Post(client,"/stock/transfer",("ItemId",Item(d).ToString()),("LocationId",Bin(d,"A").ToString()),("ToId",Bin(d,"B").ToString()),("Quantity","30"),("Reason","Synthetic bin replenishment"),("OperationKey",key),("ActorId",Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Redirect,transfer.StatusCode);Assert.Equal(2,d.Movements.Values.Single(m=>m.Type==StockMovementType.Transfer).Lines.Count);
        var detail=await client.GetStringAsync(transfer.Headers.Location);Assert.Contains("70 EA",detail);Assert.Contains("30 EA",detail);Assert.Contains("Create linked compensating transfer",detail);
        var opened=await Post(client,"/stock/counts/new",("ItemId",Item(d).ToString()),("LocationId",Bin(d,"B").ToString()),("OperationKey",Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Redirect,opened.StatusCode);var count=d.Counts.Values.Single();
        var submitted=await Post(client,$"/stock/counts/{count.Id}/submit",("Version",Convert.ToBase64String(count.RowVersion)),("CountedQuantity","28"),("Reason","Synthetic physical observation"),("OperationKey",Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Redirect,submitted.StatusCode);
        var version=Convert.ToBase64String(count.RowVersion);var decisionKey=Guid.NewGuid().ToString();
        var forged=await Post(client,$"/stock/counts/{count.Id}/decide",("Version",version),("Approve","true"),("Reason","Forged manager"),("OperationKey",Guid.NewGuid().ToString()),("Role","WarehouseManager"));
        Assert.Equal(HttpStatusCode.Forbidden,forged.StatusCode);
        await Role(client,"WarehouseManager");var page=await client.GetStringAsync($"/stock/counts/{count.Id}");Assert.Contains("Independent manager review",page);Assert.Contains("28 EA",page);
        var posted=await Post(client,$"/stock/counts/{count.Id}/decide",("Version",version),("Approve","true"),("Reason","Independent verification"),("OperationKey",decisionKey),("CountedQuantity","1000"));
        Assert.Equal(HttpStatusCode.Redirect,posted.StatusCode);Assert.Equal(28,d.Balances[(Item(d),Bin(d,"B"))].Quantity);Assert.Equal(28,d.Counts[count.Id].CountedQuantity);
        var replay=await Post(client,$"/stock/counts/{count.Id}/decide",("Version",version),("Approve","true"),("Reason","Independent verification"),("OperationKey",decisionKey));
        Assert.Equal(posted.Headers.Location,replay.Headers.Location);Assert.Single(d.Movements.Values,m=>m.CountId==count.Id);
    }
    [Theory]
    [InlineData("/stock/counts", "Physical counts", "Matching counts")]
    [InlineData("/stock/adjustments", "Adjustment proposals", "Matching proposals")]
    public async Task SharedReviewQueueRendersOriginalHeadingAndPendingLinks(string path, string title, string summary)
    {
        await using var factory = Factory();
        using var client = Client(factory);
        await Role(client, "WarehouseManager");
        var html = await client.GetStringAsync(path + "?pendingOnly=true&mine=true");
        Assert.Contains("<h1>" + title + "</h1>", html);
        Assert.Contains(summary, html);
        Assert.Contains("Your records", html);
        Assert.Contains("not necessarily eligible", html);
        Assert.Contains("/stock/counts?pendingOnly=True", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/stock/adjustments?pendingOnly=True", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]public async Task FractionalDraftAndStaleCountKeepOriginalKeyAndVersion()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();
        await Post(c,"/stock/counts/new",("ItemId",Item(d).ToString()),("LocationId",Bin(d,"A").ToString()),("OperationKey",Guid.NewGuid().ToString()));
        var count=d.Counts.Values.Single();var version=Convert.ToBase64String(count.RowVersion);var key=Guid.NewGuid().ToString();
        var bad=await Post(c,$"/stock/counts/{count.Id}/submit",("Version",version),("CountedQuantity","1.5"),("Reason","Physical draft"),("OperationKey",key));
        var html=await bad.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);Assert.Equal(key,Value(html,"OperationKey"));Assert.Contains("value=\"1.5\"",html);
        await Post(c,$"/stock/counts/{count.Id}/submit",("Version",version),("CountedQuantity","0"),("Reason","Observed zero"),("OperationKey",Guid.NewGuid().ToString()));
        await Receive(c,d,1);await Role(c,"WarehouseManager");version=Convert.ToBase64String(count.RowVersion);key=Guid.NewGuid().ToString();
        var stale=await Post(c,$"/stock/counts/{count.Id}/decide",("Version",version),("Approve","true"),("Reason","Stale review"),("OperationKey",key));
        Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);html=await stale.Content.ReadAsStringAsync();Assert.Contains("new snapshot is needed",html,StringComparison.OrdinalIgnoreCase);
        Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal(version,Value(html,"Version"));Assert.Equal(ReviewState.Submitted,d.Counts[count.Id].State);
    }
    [Fact]public async Task ProposalFactsCannotBeChangedByReviewFormAndHtmlIsEncoded()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();await Receive(c,d,5);
        var proposed=await Post(c,"/stock/adjustments/new",("ItemId",Item(d).ToString()),("LocationId",Bin(d,"A").ToString()),("Quantity","-2"),("Reason","<script>fixture</script>"),("OperationKey",Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Redirect,proposed.StatusCode);var p=d.Proposals.Values.Single();await Role(c,"WarehouseManager");
        var html=await c.GetStringAsync(proposed.Headers.Location);Assert.DoesNotContain("<script>fixture</script>",html);Assert.Contains("&lt;script&gt;fixture&lt;/script&gt;",html);
        var approved=await Post(c,$"/stock/adjustments/{p.Id}/decide",("Version",Convert.ToBase64String(p.RowVersion)),("Reason","Independent approval"),("Approve","true"),("Delta","999"),("ProposerId",FixedActor.ForRole("WarehouseManager").UserId.ToString()),("OperationKey",Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Redirect,approved.StatusCode);Assert.Equal(-2,d.Proposals[p.Id].Delta);Assert.Equal(3,d.Balances[(Item(d),Bin(d,"A"))].Quantity);
    }
    [Fact]public async Task MissingDecisionDoesNotImplicitlyRejectProposal()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();await Receive(c,d,5);
        var submitted=await Post(c,"/stock/adjustments/new",("ItemId",Item(d).ToString()),("LocationId",Bin(d,"A").ToString()),("Quantity","-2"),("Reason","Review fixture"),("OperationKey",Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Redirect,submitted.StatusCode);var p=d.Proposals.Values.Single();await Role(c,"WarehouseManager");
        var version=Convert.ToBase64String(p.RowVersion);var key=Guid.NewGuid().ToString();
        var missing=await Post(c,$"/stock/adjustments/{p.Id}/decide",("Version",version),("Reason","Review fixture"),("OperationKey",key));
        Assert.Equal(HttpStatusCode.BadRequest,missing.StatusCode);var html=await missing.Content.ReadAsStringAsync();
        Assert.Contains("Choose approval or rejection",html);Assert.Contains("review-Approve",html);Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal(ReviewState.Submitted,p.State);Assert.Equal(5,d.Balances[(Item(d),Bin(d,"A"))].Quantity);
        var rejected=await Post(c,$"/stock/adjustments/{p.Id}/decide",("Version",version),("Approve","false"),("Reason","Review fixture"),("OperationKey",key));
        Assert.Equal(HttpStatusCode.Redirect,rejected.StatusCode);Assert.Equal(ReviewState.Rejected,d.Proposals[p.Id].State);Assert.Equal(5,d.Balances[(Item(d),Bin(d,"A"))].Quantity);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")]
    public async Task NonStockRolesCannotReadQueuesOrPost(string role)
    {
        await using var f=Factory();using var c=Client(f);await Role(c,role);
        foreach(var path in new[]{"/stock/counts","/stock/adjustments","/stock/transfer","/stock/counts/new","/stock/adjustments/new"})Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(c,"/stock/counts/new",("ItemId",Guid.NewGuid().ToString()),("LocationId",Guid.NewGuid().ToString()),("OperationKey",Guid.NewGuid().ToString()))).StatusCode);
    }
    [Fact]public async Task DraftIdScopeIsHiddenAndCountOpeningRequiresCsrfAndPost()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();
        Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/stock/counts/new")).StatusCode);Assert.Empty(d.Counts);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync("/stock/counts/new",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        await Post(c,"/stock/counts/new",("ItemId",Item(d).ToString()),("LocationId",Bin(d,"A").ToString()),("OperationKey",Guid.NewGuid().ToString()));var count=d.Counts.Values.Single();
        await Role(c,"WarehouseManager");Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/stock/counts/{count.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(c,$"/stock/counts/{count.Id}/cancel",("Version",Convert.ToBase64String(count.RowVersion)),("Reason","Not owner"),("OperationKey",Guid.NewGuid().ToString()))).StatusCode);
    }
    [Fact]public void ReviewQueuesAndFilteredIndexesArePreparedWithoutSqlConnection()
    {
        using var db=Db();var sql=db.Database.GenerateCreateScript();Assert.Contains("UX_Movement_Count",sql);Assert.Contains("[CountId] IS NOT NULL",sql);
        Assert.Contains("UX_Movement_Adjustment",sql);Assert.Contains("CK_Count_Independent",sql);Assert.Contains("CK_Adjustment_Independent",sql);
        Assert.Contains("SnapshotRowVersion",sql);
        Assert.Contains("ORDER BY",StockReviewStore.Counts(db,new(2,true,true),Guid.NewGuid()).Skip(25).Take(25).ToQueryString());
        Assert.Contains("ORDER BY",StockReviewStore.Adjustments(db,new(2,true,true),Guid.NewGuid()).Skip(25).Take(25).ToQueryString());
    }
    [Fact]public async Task SubmittedFactsAndFinalHistoryAreProtectedBeforeDatabaseAccess()
    {
        await using var db=Db();var counter=Guid.NewGuid();var now=DateTimeOffset.UtcNow;var version=BitConverter.GetBytes(1L);
        var count=new InventoryCount(Guid.NewGuid(),Guid.NewGuid(),"EA",1,version,counter,now){RowVersion=version};count.Submit(counter,1,"Observed",version,now);
        db.Attach(count);db.Entry(count).Property(x=>x.CountedQuantity).CurrentValue=2;
        Assert.Equal("SubmittedFactsAreImmutable",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync())).Code);db.ChangeTracker.Clear();
        count.Decide(Guid.NewGuid(),true,"Verified",version,now);db.Attach(count);db.Entry(count).Property(x=>x.DecisionReason).CurrentValue="Tampered";
        Assert.Equal("ReviewHistoryIsImmutable",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync())).Code);
    }
    [Fact]public void ZeroVarianceTouchForcesAnEfUpdateEvenWithSameTimestamp()
    {
        using var db=Db();var now=DateTimeOffset.UtcNow;var b=new StockBalance(Guid.NewGuid(),Guid.NewGuid());b.ApplyDelta(1,"EA",now);b.RowVersion=BitConverter.GetBytes(1L);db.Attach(b);
        new SqlStockStore(db).Touch(b,b.RowVersion.ToArray(),now);
        Assert.True(db.Entry(b).Property(x=>x.UpdatedAtUtc).IsModified);Assert.False(db.Entry(b).Property(x=>x.Quantity).IsModified);Assert.Equal(EntityState.Modified,db.Entry(b).State);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task UnknownOutcomeKeepsReviewAndTransferPayloadWithoutFollowupQueries(bool review)
    {
        await using var f=Factory().WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddScoped<IStockReviewService,_UnknownReviewOutcome>()));
        using var c=Client(f);await Role(c,"WarehouseManager");var id=Guid.NewGuid();var key=Guid.NewGuid().ToString();var version=Convert.ToBase64String(BitConverter.GetBytes(1L));
        var response=review?await Post(c,$"/stock/counts/{id}/decide",("Version",version),("Reason","Synthetic original reason"),("Approve","true"),("OperationKey",key))
            :await Post(c,"/stock/transfer",("ItemId",id.ToString()),("LocationId",Guid.NewGuid().ToString()),("ToId",Guid.NewGuid().ToString()),("Quantity","2"),("Reason","Synthetic original reason"),("OperationKey",key));
        var html=await response.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);Assert.Equal(key,Value(html,"OperationKey"));
        Assert.Contains("Synthetic original reason",html);if(review){Assert.Equal(version,Value(html,"Version"));Assert.Equal("true",Value(html,"Approve"));}
    }
    private static NiawmsDbContext Db()=>new(new DbContextOptionsBuilder<NiawmsDbContext>().UseSqlServer("Server=invalid;Database=ModelOnly;Integrated Security=true").Options);
}
public sealed class _UnknownReviewOutcome:IStockReviewService
{
    public Task<PostedOperation> TransferAsync(TransferStockCommand command)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<OperationResult> DecideCountAsync(CountDecisionCommand command)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<OperationResult> OpenCountAsync(OpenCountCommand command)=>throw new InvalidOperationException();
    public Task<OperationResult> SubmitCountAsync(SubmitCountCommand command)=>throw new InvalidOperationException();
    public Task<OperationResult> CancelCountAsync(CancelCountCommand command)=>throw new InvalidOperationException();
    public Task<OperationResult> SubmitAdjustmentAsync(SubmitAdjustmentCommand command)=>throw new InvalidOperationException();
    public Task<OperationResult> DecideAdjustmentAsync(AdjustmentDecisionCommand command)=>throw new InvalidOperationException();
    public Task<NIAWMS.Application.Common.Pagination.Page<CountRow>> CountsAsync(ReviewSearch search)=>throw new InvalidOperationException("No database followup");
    public Task<NIAWMS.Application.Common.Pagination.Page<AdjustmentRow>> AdjustmentsAsync(ReviewSearch search)=>throw new InvalidOperationException("No database followup");
    public Task<CountDetails> CountAsync(Guid id)=>throw new InvalidOperationException("No database followup");
    public Task<AdjustmentDetails> AdjustmentAsync(Guid id)=>throw new InvalidOperationException("No database followup");
}
