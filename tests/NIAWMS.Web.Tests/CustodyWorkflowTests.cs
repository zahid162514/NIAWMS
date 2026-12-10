using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using NIAWMS.Infrastructure.Custody;
using NIAWMS.Infrastructure.Requests;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;

using NIAWMS.Infrastructure.Persistence;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;
namespace NIAWMS.Web.Tests;
public sealed class CustodyWorkflowTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory()=>new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static HttpClient Client(WebApplicationFactory<PreviewEntryPoint> f)=>f.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Value(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\""+name+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    private static async Task<HttpResponseMessage> Post(HttpClient c,string path,params(string,string)[] fields)
    {var html=await c.GetStringAsync("/preview");return await c.PostAsync(path,new FormUrlEncodedContent(fields.Select(x=>new KeyValuePair<string,string>(x.Item1,x.Item2)).Append(new("__RequestVerificationToken",Value(html,"__RequestVerificationToken")))));}
    private static async Task Role(HttpClient c,string role)=>Assert.Equal(HttpStatusCode.Redirect,(await Post(c,"/preview/role",("role",role))).StatusCode);
    private static EquipmentRequest Approved(SyntheticWorkspace d,string role="Employee")
    {
        var e=d.Employees.Single(e=>e.Id==FixedActor.ForRole(role).EmployeeId);var now=DateTimeOffset.UtcNow;var r=new EquipmentRequest(e.Id,d.Assets.Values.First().Id,"Synthetic approved use",now.AddHours(-1),now.AddDays(1),now);r.Submit(e.DepartmentId,now);r.Decide(true,now);d.Add(r);return r;
    }
    private static Task<HttpResponseMessage> Issue(HttpClient c,SyntheticWorkspace d,EquipmentRequest r,string? key=null,string? assetVersion=null)=>Post(c,$"/custody/checkout/{r.Id}",("ScannedAssetId",r.AssetId.ToString()),("ConditionOut","Good"),("RequestVersion",Convert.ToBase64String(r.RowVersion)),("AssetVersion",assetVersion??Convert.ToBase64String(d.Assets[r.AssetId].RowVersion)),("OperationKey",key??Guid.NewGuid().ToString()),("EmployeeId",Guid.NewGuid().ToString()),("DueAtUtc","2099-01-01"),("ActorId",Guid.NewGuid().ToString()));
    private static async Task<HttpResponseMessage> Receive(HttpClient c,SyntheticWorkspace d,Guid id,bool damaged=false,string? key=null,string? custodyVersion=null,string? assetVersion=null,string? requestVersion=null)
    {
        var custody=d.Custodies[id];var h=d.Checkouts[custody.CheckoutId];return await Post(c,$"/custody/{id}/return",("ScannedAssetId",custody.AssetId.ToString()),("ReceivingLocationId",d.Locations.Values.Last().Id.ToString()),("ConditionIn",damaged?"Damaged":"Good"),("Inspection",damaged?"Failed":"Passed"),("InspectionNotes","<script>synthetic inspection</script>"),("PhysicalReceived","true"),
            ("CustodyVersion",custodyVersion??Convert.ToBase64String(custody.RowVersion)),("AssetVersion",assetVersion??Convert.ToBase64String(d.Assets[custody.AssetId].RowVersion)),("RequestVersion",requestVersion??Convert.ToBase64String(d.Requests[h.RequestId].RowVersion)),("OperationKey",key??Guid.NewGuid().ToString()));
    }
    [Fact]public async Task ApprovedMatchIssueInspectedReturnAndReplayRunThroughRealRoutes()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var r=Approved(d);var tag=d.Assets[r.AssetId].AssetTag;
        var before=await c.GetStringAsync($"/custody/checkout/{r.Id}");Assert.Contains("Match tag only",before);Assert.DoesNotContain("Confirm physical handover</button>",before);Assert.Empty(d.Custodies);
        var matched=await c.GetStringAsync($"/custody/checkout/{r.Id}?tag={tag}");Assert.Contains("Confirm physical handover",matched);Assert.Empty(d.Checkouts);
        var issued=await Issue(c,d,r);Assert.Equal(HttpStatusCode.Redirect,issued.StatusCode);var custody=d.Custodies.Values.Single();Assert.Equal(r.RequesterEmployeeId,custody.EmployeeId);Assert.Equal(r.ExpectedReturnUtc,d.Checkouts[custody.CheckoutId].DueAtUtc);
        var detail=await c.GetStringAsync(issued.Headers.Location);Assert.Contains("custody open",detail);Assert.Contains("Receive physical return",detail);Assert.DoesNotContain("2099",detail);
        var unscanned=await c.GetStringAsync($"/custody/{custody.Id}/return");Assert.DoesNotContain("Confirm inspected physical return</button>",unscanned);
        var scanned=await c.GetStringAsync($"/custody/{custody.Id}/return?tag={tag}");Assert.Contains("Confirm inspected physical return",scanned);
        var cv=Convert.ToBase64String(custody.RowVersion);var av=Convert.ToBase64String(d.Assets[r.AssetId].RowVersion);var rv=Convert.ToBase64String(r.RowVersion);var key=Guid.NewGuid().ToString();
        var returned=await Receive(c,d,custody.Id,true,key,cv,av,rv);Assert.Equal(HttpStatusCode.Redirect,returned.StatusCode);Assert.Equal(returned.Headers.Location,(await Receive(c,d,custody.Id,true,key,cv,av,rv)).Headers.Location);Assert.Single(d.Returns);Assert.Single(d.Tickets);Assert.Single(d.ServiceActions);Assert.Equal(RequestState.Closed,d.Requests[r.Id].State);
        detail=await c.GetStringAsync(returned.Headers.Location);Assert.Contains("custody closed",detail);Assert.Contains("Fault recorded",detail);Assert.Contains("&lt;script&gt;synthetic inspection&lt;/script&gt;",detail);Assert.DoesNotContain("<script>synthetic",detail);Assert.DoesNotContain("Receive physical return</a>",detail);
        Assert.Equal(HttpStatusCode.Conflict,(await Receive(c,d,custody.Id,true)).StatusCode);
        var request=await c.GetStringAsync($"/requests/{r.Id}");Assert.Contains("Physical handover recorded",request);Assert.Contains("Physical return inspected",request);Assert.Contains("Request closed",request);Assert.DoesNotContain("Confirm cancellation",request);
    }
    [Fact]public async Task ScopedCustodyDetailAndAssetContextDoNotLeakOtherCustodians()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var r=Approved(d,"WarehouseManager");await Issue(c,d,r);var custody=d.Custodies.Values.Single();
        await Role(c,"Employee");Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/custody/{custody.Id}")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/custody/lookup?Tag={d.Assets[r.AssetId].AssetTag}")).StatusCode);
        var basic=await c.GetStringAsync($"/assets/{r.AssetId}");Assert.Contains("Issued",basic);Assert.DoesNotContain("Synthetic WarehouseManager",basic);Assert.DoesNotContain(custody.Id.ToString(),basic);
        await Role(c,"DepartmentManager");Assert.Contains("Synthetic WarehouseManager",await c.GetStringAsync($"/custody/{custody.Id}"));d.Employees.Single(e=>e.Id==FixedActor.ForRole("DepartmentManager").EmployeeId).DepartmentId=SyntheticPeople.ItId;
        Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/custody/{custody.Id}")).StatusCode);
        await Role(c,"Auditor");var audit=await c.GetStringAsync($"/custody/{custody.Id}");Assert.Contains("Synthetic WarehouseManager",audit);Assert.DoesNotContain("Receive physical return</a>",audit);Assert.DoesNotContain("Confirm physical handover",audit);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("Auditor")]
    public async Task NonWarehouseRolesCannotOpenOperationalFormsOrPost(string role)
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var r=Approved(d);await Issue(c,d,r);var id=d.Custodies.Keys.Single();await Role(c,role);
        foreach(var path in new[]{"/custody/approved",$"/custody/checkout/{r.Id}",$"/custody/{id}/return"})Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Issue(c,d,r)).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await Receive(c,d,id)).StatusCode);Assert.Empty(d.Returns);
    }
    [Fact]public async Task ScannerGetWrongTagAndCsrfChecksNeverChangeCustody()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var r=Approved(d);var audit=d.Audit.Count;
        var wrong=await c.GetAsync($"/custody/checkout/{r.Id}?tag=IT-001");Assert.Equal(HttpStatusCode.BadRequest,wrong.StatusCode);Assert.DoesNotContain("Confirm physical handover</button>",await wrong.Content.ReadAsStringAsync());
        for(var i=0;i<2;i++)Assert.Equal(HttpStatusCode.Redirect,(await c.GetAsync("/custody/lookup?Tag=CAM-001")).StatusCode);
        Assert.Empty(d.Custodies);Assert.Equal(audit,d.Audit.Count);Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync($"/custody/checkout/{r.Id}",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
    }
    [Fact]public async Task InspectionValidationPreservesOriginalVersionKeyAndHumanDraft()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var r=Approved(d);await Issue(c,d,r);var custody=d.Custodies.Values.Single();var key=Guid.NewGuid().ToString();var version=Convert.ToBase64String(custody.RowVersion);
        var bad=await Post(c,$"/custody/{custody.Id}/return",("ScannedAssetId",r.AssetId.ToString()),("ReceivingLocationId",d.Locations.Keys.First().ToString()),("ConditionIn","MissingComponents"),("Inspection","Passed"),("InspectionNotes","Synthetic incomplete case"),("PhysicalReceived","true"),("CustodyVersion",version),("AssetVersion",Convert.ToBase64String(d.Assets[r.AssetId].RowVersion)),("RequestVersion",Convert.ToBase64String(r.RowVersion)),("OperationKey",key));
        Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);var html=await bad.Content.ReadAsStringAsync();Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal(version,Value(html,"CustodyVersion"));Assert.Contains("Synthetic incomplete case",html);Assert.Empty(d.Returns);Assert.Null(d.Custodies[custody.Id].ClosedAtUtc);
    }
    [Fact]public async Task CameraLabelResolutionAcceptsOnlyCanonicalAssetLinksAndDoesNotMutateCustody()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();
        var asset=d.Assets.Values.First();var links=f.Services.GetRequiredService<AssetLinkOptions>();
        var result=await c.GetStringAsync("/assets/scan-tag?payload="+Uri.EscapeDataString(links.ForAsset(asset.Id)));
        Assert.Contains(asset.AssetTag,result);Assert.Empty(d.Custodies);Assert.Empty(d.Checkouts);
        foreach(var payload in new[]{"https://example.invalid/assets/"+asset.Id,links.ForAsset(asset.Id)+"?extra=1","CAM-001"})
            Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync("/assets/scan-tag?payload="+Uri.EscapeDataString(payload))).StatusCode);
    }
    [Fact]public void SqlSchemaAndScopedQueriesArePreparedWithoutDatabaseAccess()
    {
        using var db=Db();var script=db.Database.GenerateCreateScript();Assert.Contains("UX_Custody_OneOpenPerAsset",script);Assert.Contains("[ClosedAtUtc] IS NULL",script);Assert.Contains("UX_Checkout_Request",script);Assert.Contains("UX_Return_Custody",script);Assert.Contains("UX_Ticket_SourceReturn",script);Assert.Contains("CK_Return_Physical",script);Assert.Contains("CK_Return_Consistent",script);
        var scope=new RequestScope(Guid.NewGuid(),Guid.NewGuid(),false,true);
        var sql=CustodyStore.Rows(db,scope).Where(c=>c.ClosedUtc==null&&c.DueUtc<DateTimeOffset.UtcNow).OrderBy(c=>c.DueUtc).ThenBy(c=>c.Id).Skip(25).Take(25).ToQueryString();Assert.Contains("DepartmentIdAtIssue",sql);Assert.Contains("WHERE",sql);Assert.Contains("ORDER BY",sql);
        Assert.Contains("ORDER BY",CustodyStore.ApprovedRequests(db,null).OrderBy(r=>r.DueUtc).ThenBy(r=>r.Id).Skip(25).Take(25).ToQueryString());
        Assert.Contains("ORDER BY",RequestStore.Rows(db,scope).Where(r=>db.EquipmentRequests.Select(x=>x.Id).Contains(r.Id)).OrderByDescending(r=>r.CreatedUtc).ThenBy(r=>r.Id).Skip(25).Take(25).ToQueryString());
        Assert.Contains("ORDER BY",RequestStore.Eligible(db).Where(a=>a.Tag.Contains("CAM")||a.Item.Contains("camera")).OrderBy(a=>a.Tag).ThenBy(a=>a.Id).Take(25).ToQueryString());
        Assert.Contains("WHERE",RequestStore.Eligible(db).Where(a=>a.Id==Guid.NewGuid()).ToQueryString());
    }
    [Fact]public async Task CustodyAndReturnHistoryAreProtectedBeforeAnySqlCall()
    {
        await using var db=Db();var now=DateTimeOffset.UtcNow;var r=new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"Synthetic",now.AddHours(-1),now.AddDays(1),now);r.Submit(Guid.NewGuid(),now);r.Decide(true,now);var h=new Checkout(r,Guid.NewGuid(),AssetCondition.Good,now);db.Attach(h);db.Entry(h).Property(x=>x.ConditionOut).CurrentValue=AssetCondition.Fair;
        Assert.Equal("CustodyHistoryIsImmutable",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync())).Code);db.ChangeTracker.Clear();var custody=new AssetCustody(h){RowVersion=BitConverter.GetBytes(1L)};custody.Close(custody.RowVersion,now);db.Attach(custody);db.Entry(custody).Property(x=>x.ClosedAtUtc).CurrentValue=null;
        Assert.Equal("CustodyHistoryIsImmutable",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync())).Code);
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task UnknownOutcomePreservesExactCheckoutOrReturnWithoutFollowupQueries(bool receive)
    {
        await using var f=Factory().WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddScoped<ICustodyService,UnknownCustodyOutcome>()));using var c=Client(f);await Role(c,"WarehouseOperator");var key=Guid.NewGuid().ToString();var version=Convert.ToBase64String(BitConverter.GetBytes(1L));var id=Guid.NewGuid();
        var fields=new List<(string,string)>{("ScannedAssetId",Guid.NewGuid().ToString()),("AssetVersion",version),("RequestVersion",version),("OperationKey",key)};
        if(receive)fields.AddRange(new[]{("CustodyVersion",version),("ReceivingLocationId",Guid.NewGuid().ToString()),("ConditionIn","Good"),("Inspection","Passed"),("InspectionNotes","Original synthetic inspection"),("PhysicalReceived","true")});else fields.Add(("ConditionOut","Good"));
        var response=await Post(c,receive?$"/custody/{id}/return":$"/custody/checkout/{id}",fields.ToArray());Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal(version,Value(html,"AssetVersion"));Assert.Equal(version,Value(html,"RequestVersion"));if(receive)Assert.Contains("Original synthetic inspection",html);
    }
    private static NiawmsDbContext Db()=>new(new DbContextOptionsBuilder<NiawmsDbContext>().UseSqlServer("Server=invalid;Database=ModelOnly;Integrated Security=true").Options);
}
public sealed class UnknownCustodyOutcome:ICustodyService
{
    public Task<OperationResult> CheckoutAsync(CheckoutAssetCommand c)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<OperationResult> ReturnAsync(ReturnAssetCommand c)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<Page<CustodyRow>> ListAsync(CustodySearch s)=>throw new InvalidOperationException("No followup query");
    public Task<Page<RequestRow>> ApprovedAsync(int page=1,Guid? assetId=null)=>throw new InvalidOperationException("No followup query");
    public Task<CustodyLookup> LookupAsync(string tag)=>throw new InvalidOperationException("No followup query");
    public Task<IssuePreparation> PrepareAsync(Guid id)=>throw new InvalidOperationException("No followup query");
    public Task<CustodyDetails> DetailsAsync(Guid id)=>throw new InvalidOperationException("No followup query");
    public Task<IReadOnlyList<LocationChoice>> LocationsAsync()=>throw new InvalidOperationException("No followup query");
}
