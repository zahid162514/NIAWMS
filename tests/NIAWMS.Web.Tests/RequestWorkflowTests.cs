using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Requests;
using NIAWMS.Infrastructure.Requests;
using NIAWMS.Web.Features.Requests;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;

using NIAWMS.Infrastructure.Persistence;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;

namespace NIAWMS.Web.Tests;
public sealed class RequestWorkflowTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory()=>new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static HttpClient Client(WebApplicationFactory<PreviewEntryPoint> f)=>f.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Value(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\""+name+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    private static async Task<HttpResponseMessage> Post(HttpClient c,string path,params(string,string)[] fields)
    {var html=await c.GetStringAsync("/preview");return await c.PostAsync(path,new FormUrlEncodedContent(fields.Select(x=>new KeyValuePair<string,string>(x.Item1,x.Item2)).Append(new("__RequestVerificationToken",Value(html,"__RequestVerificationToken")))));}
    private static async Task Role(HttpClient c,string role)=>Assert.Equal(HttpStatusCode.Redirect,(await Post(c,"/preview/role",("role",role))).StatusCode);
    private static Task<HttpResponseMessage> Save(HttpClient c,SyntheticWorkspace d,string? key=null,string purpose="Synthetic recording")=>Post(c,"/requests/save",("AssetId",d.Assets.Values.First().Id.ToString()),("Purpose",purpose),
        ("From",DateTime.UtcNow.AddDays(1).AddHours(6).ToString("yyyy-MM-ddTHH:mm")),("Due",DateTime.UtcNow.AddDays(2).AddHours(6).ToString("yyyy-MM-ddTHH:mm")),("OperationKey",key??Guid.NewGuid().ToString()),("RequesterEmployeeId",Guid.NewGuid().ToString()),("DepartmentIdAtSubmission",SyntheticPeople.ItId.ToString()),("State","Approved"));
    private static Task<HttpResponseMessage> Action(HttpClient c,EquipmentRequest r,string action,string? key=null,string reason="",string? approve=null,string? version=null)=>Post(c,$"/requests/{r.Id}/{action}",("Version",version??Convert.ToBase64String(r.RowVersion)),("OperationKey",key??Guid.NewGuid().ToString()),("Reason",reason),("Approve",approve??""));
    [Fact]public async Task EmployeeDraftSubmitIndependentApprovalReplayAndCancellationUseRealRoutes()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"Employee");var d=f.Services.GetRequiredService<SyntheticWorkspace>();
        var created=await Save(c,d,purpose:"<script>synthetic</script>");Assert.Equal(HttpStatusCode.Redirect,created.StatusCode);var r=d.Requests.Values.Single();Assert.Equal(FixedActor.ForRole("Employee").EmployeeId,r.RequesterEmployeeId);Assert.Null(r.DepartmentIdAtSubmission);Assert.Equal(RequestState.Draft,r.State);
        var detail=await c.GetStringAsync(created.Headers.Location);Assert.Contains("&lt;script&gt;synthetic&lt;/script&gt;",detail);Assert.Contains("Confirm &amp; submit",detail);
        Assert.Equal(HttpStatusCode.Redirect,(await Action(c,r,"submit")).StatusCode);Assert.Equal(SyntheticPeople.ProductionId,r.DepartmentIdAtSubmission);
        Assert.Equal(HttpStatusCode.Conflict,(await c.GetAsync($"/requests/{r.Id}/edit")).StatusCode);
        await Role(c,"DepartmentManager");Assert.Contains(r.AssetId==Guid.Empty?"impossible":d.Assets[r.AssetId].AssetTag,await c.GetStringAsync("/requests/queue"));
        var version=Convert.ToBase64String(r.RowVersion);var key=Guid.NewGuid().ToString();var approved=await Action(c,r,"decide",key,approve:"true",version:version);
        Assert.Equal(HttpStatusCode.Redirect,approved.StatusCode);Assert.Equal(approved.Headers.Location,(await Action(c,r,"decide",key,approve:"true",version:version)).Headers.Location);Assert.Single(d.Decisions);
        detail=await c.GetStringAsync(approved.Headers.Location);Assert.Contains("awaiting issue",detail);Assert.Contains("not reserved",detail);Assert.Empty(d.Movements);
        await Role(c,"Employee");Assert.Equal(HttpStatusCode.Redirect,(await Action(c,r,"cancel",reason:"Plans changed")).StatusCode);Assert.Equal(RequestState.Cancelled,r.State);Assert.Single(d.Decisions);
    }
    [Fact]public async Task ScopeHidesDraftsOtherDepartmentAndNonOwnerEdits()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"Employee");var d=f.Services.GetRequiredService<SyntheticWorkspace>();await Save(c,d);var r=d.Requests.Values.Single();
        await Role(c,"WarehouseManager");Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/requests/{r.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Post(c,"/requests/save",("Id",r.Id.ToString()),("AssetId",r.AssetId.ToString()),("Purpose","Forged"),("From","2026-12-01T10:00"),("Due","2026-12-02T10:00"),("Version",Convert.ToBase64String(r.RowVersion)),("OperationKey",Guid.NewGuid().ToString()))).StatusCode);
        await Role(c,"Employee");await Action(c,r,"submit");d.Employees.Single(e=>e.Id==FixedActor.ForRole("DepartmentManager").EmployeeId).DepartmentId=SyntheticPeople.ItId;await Role(c,"DepartmentManager");
        Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/requests/{r.Id}")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await Action(c,r,"decide",approve:"true")).StatusCode);Assert.Empty(d.Decisions);
    }
    [Fact]public async Task SelfReviewRejectionReasonAndStaleVersionCannotBeBypassed()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"DepartmentManager");var d=f.Services.GetRequiredService<SyntheticWorkspace>();await Save(c,d);var own=d.Requests.Values.Single();await Action(c,own,"submit");
        Assert.Equal(HttpStatusCode.BadRequest,(await Action(c,own,"decide",approve:"true")).StatusCode);Assert.Empty(d.Decisions);
        await Role(c,"Employee");await Save(c,d);var r=d.Requests.Values.Single(x=>x.Id!=own.Id);await Action(c,r,"submit");var original=Convert.ToBase64String(r.RowVersion);await Role(c,"DepartmentManager");
        var missing=await Action(c,r,"decide",approve:"false");Assert.Equal(HttpStatusCode.BadRequest,missing.StatusCode);Assert.Contains("reason",await missing.Content.ReadAsStringAsync());Assert.Empty(d.Decisions);
        Assert.Equal(HttpStatusCode.Redirect,(await Action(c,r,"decide",reason:"Dates conflict",approve:"false")).StatusCode);Assert.Equal(RequestState.Rejected,r.State);
        var stale=await Action(c,r,"decide",approve:"true",version:original);Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);Assert.Equal(original,Value(await stale.Content.ReadAsStringAsync(),"Version"));Assert.Single(d.Decisions);
    }
    [Theory][InlineData("Auditor")][InlineData("WarehouseOperator")][InlineData("Employee")]
    public async Task QueueAndDecisionAreRoleProtected(string role)
    {await using var f=Factory();using var c=Client(f);await Role(c,role);Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/requests/queue")).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await Post(c,$"/requests/{Guid.NewGuid()}/decide",("Version",Convert.ToBase64String(BitConverter.GetBytes(1L))),("OperationKey",Guid.NewGuid().ToString()),("Approve","true"))).StatusCode);}
    [Fact]public async Task FormsRequirePostCsrfAndKeepDateErrorsAndOperationKey()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"Employee");var d=f.Services.GetRequiredService<SyntheticWorkspace>();Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/requests/new")).StatusCode);Assert.Empty(d.Requests);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync("/requests/save",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        var key=Guid.NewGuid().ToString();var bad=await Post(c,"/requests/save",("AssetId",d.Assets.Values.First().Id.ToString()),("Purpose","Synthetic purpose"),("From","2026-12-01T12:00Z"),("Due","2026-12-01T13:00"),("OperationKey",key));
        Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);var html=await bad.Content.ReadAsStringAsync();Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal("2026-12-01T12:00Z",Value(html,"From"));Assert.Empty(d.Requests);
    }
    [Fact]public async Task AssetPickerUsesScopedReadOnlySearchAndFallbackKeepsUnsavedDraft()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"Employee");var d=f.Services.GetRequiredService<SyntheticWorkspace>();
        var asset=d.Assets.Values.First();var key=Guid.NewGuid().ToString();
        var search=await c.GetAsync("/requests/asset-options?term="+Uri.EscapeDataString(asset.AssetTag));
        Assert.Equal(HttpStatusCode.OK,search.StatusCode);Assert.Contains("application/json",search.Content.Headers.ContentType!.MediaType!);
        var json=await search.Content.ReadAsStringAsync();Assert.Contains(asset.Id.ToString(),json);Assert.Contains("\"rows\"",json);Assert.Contains("\"pages\"",json);
        var empty=await c.GetStringAsync("/requests/asset-options?term=no-matching-asset-xyz");Assert.Contains("\"total\":0",empty);
        var draft=await Post(c,"/requests/search-draft",("AssetId",asset.Id.ToString()),("Purpose","Unsaved <draft>"),("From","2026-12-01T10:00"),("Due","2026-12-02T10:00"),("OperationKey",key),("term","no-matching-asset-xyz"),("page","1"));
        Assert.Equal(HttpStatusCode.OK,draft.StatusCode);var html=await draft.Content.ReadAsStringAsync();Assert.Contains("Unsaved &lt;draft&gt;",html);Assert.Contains(asset.Id.ToString(),html);Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal("2026-12-01T10:00",Value(html,"From"));Assert.Equal("2026-12-02T10:00",Value(html,"Due"));Assert.Empty(d.Requests);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync("/requests/search-draft",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        await Role(c,"Auditor");Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/requests/asset-options")).StatusCode);
    }
    [Fact]public async Task FallbackSearchKeepsExistingDraftVersionAndDoesNotSaveChanges()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"Employee");var d=f.Services.GetRequiredService<SyntheticWorkspace>();await Save(c,d);var r=d.Requests.Values.Single();
        var version=Convert.ToBase64String(r.RowVersion);var key=Guid.NewGuid().ToString();
        var response=await Post(c,"/requests/search-draft",("Id",r.Id.ToString()),("AssetId",r.AssetId.ToString()),("Purpose","Uncommitted edit"),("From","2026-12-01T10:00"),("Due",""),("Version",version),("OperationKey",key),("term","no-match"));
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Contains("Uncommitted edit",html);Assert.Equal(version,Value(html,"Version"));Assert.Equal(key,Value(html,"OperationKey"));Assert.NotEqual("Uncommitted edit",r.Purpose);Assert.Equal(version,Convert.ToBase64String(r.RowVersion));
        await Role(c,"WarehouseManager");Assert.Equal(HttpStatusCode.NotFound,(await Post(c,"/requests/search-draft",("Id",r.Id.ToString()),("AssetId",r.AssetId.ToString()),("Purpose","Forged"),("Version",version),("OperationKey",key))).StatusCode);
    }
    [Fact]public async Task DecisionWorkspaceRetainsRejectedInputAndRequiresExplicitReloadAfterConflict()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"Employee");var d=f.Services.GetRequiredService<SyntheticWorkspace>();await Save(c,d);var r=d.Requests.Values.Single();await Action(c,r,"submit");await Role(c,"DepartmentManager");
        var queue=await c.GetStringAsync("/requests/queue");Assert.Contains("Awaiting independent review",queue);Assert.Contains("Review request",queue);
        var details=await c.GetStringAsync($"/requests/{r.Id}");Assert.Contains("Choose a decision",details);Assert.Contains("Requested duration",details);
        var key=Guid.NewGuid().ToString();var version=Convert.ToBase64String(r.RowVersion);
        var failed=await Action(c,r,"decide",key,approve:"false",version:version);Assert.Equal(HttpStatusCode.BadRequest,failed.StatusCode);var html=await failed.Content.ReadAsStringAsync();Assert.Contains("decision-Reason",html);Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal(version,Value(html,"Version"));Assert.Empty(d.Decisions);
        var success=await Action(c,r,"decide",reason:"Schedule conflict",approve:"false");Assert.Equal(HttpStatusCode.Redirect,success.StatusCode);html=await c.GetStringAsync(success.Headers.Location);Assert.Contains("confirmed",html);Assert.Contains("Rejected",html);Assert.Contains("Schedule conflict",html);
        var stale=await Action(c,r,"decide",approve:"true",version:version);Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);html=await stale.Content.ReadAsStringAsync();Assert.Contains("Reload latest request and version",html);Assert.DoesNotContain("Choose a decision",html);Assert.Single(d.Decisions);
    }
    [Fact]public void ProgressTracksRealEventsAndStopsAtTerminalBranches()
    {
        var now=DateTimeOffset.UtcNow;var r=new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"Test",now,now.AddDays(1),now);
        Assert.Equal("Draft",RequestPresentation.Progress(r).Single(x=>x.Kind=="current").Label);
        r.Submit(Guid.NewGuid(),now);r.Decide(false,now);
        var steps=RequestPresentation.Progress(r);Assert.Equal(new[]{"Draft","Submitted","Rejected"},steps.Select(x=>x.Label));Assert.Equal("current",steps.Last().Kind);
        var cancelled=new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"Test",now,now.AddDays(1),now);cancelled.Submit(Guid.NewGuid(),now);cancelled.Decide(true,now);cancelled.Cancel("Changed",now);
        Assert.Equal(new[]{"Draft","Submitted","Approved","Cancelled"},RequestPresentation.Progress(cancelled).Select(x=>x.Label));
        var completed=new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"Test",now,now.AddDays(1),now);completed.Submit(Guid.NewGuid(),now);completed.Decide(true,now);completed.Issue(now);completed.RecordReturn(now);completed.Close(now);
        Assert.Equal("Closed",RequestPresentation.Progress(completed).Single(x=>x.Kind=="current").Label);
    }
    [Fact]public void DhakaParsingIsExplicitAndIndependentOfServerTimeZone()
    {var time=RequestPresentation.Parse("2026-12-01T10:15");Assert.Equal(new DateTimeOffset(2026,12,1,4,15,0,TimeSpan.Zero),time);Assert.Equal("2026-12-01T10:15",RequestPresentation.InputTime(time));Assert.Throws<RuleException>(()=>RequestPresentation.Parse("2026-12-01T10:15+06:00"));}
    [Fact]public void SqlConstraintsScopedQueryAndRequestReceiptShapeArePreparedOffline()
    {
        using var db=Db();var sql=db.Database.GenerateCreateScript();Assert.Contains("UX_RequestDecision_Request",sql);Assert.Contains("CK_RequestDecision_Independent",sql);Assert.Contains("CK_Request_Dates",sql);Assert.Contains("CK_Request_Submission",sql);Assert.Contains("[ResultKind] IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset','Asset') AND [ResultBalance] IS NULL",sql);
        var query=RequestStore.Scoped(db.EquipmentRequests,new(Guid.NewGuid(),Guid.NewGuid(),false,true)).ToQueryString();Assert.Contains("SubmittedAtUtc",query);Assert.Contains("DepartmentIdAtSubmission",query);Assert.Contains("RequesterEmployeeId",query);
    }
    [Fact]public async Task PersistenceRejectsSubmittedFactTamperingAndDecisionChangesBeforeSqlAccess()
    {
        await using var db=Db();var now=DateTimeOffset.UtcNow;var r=new EquipmentRequest(Guid.NewGuid(),Guid.NewGuid(),"Synthetic",now,now.AddDays(1),now);r.Submit(Guid.NewGuid(),now);db.Attach(r);db.Entry(r).Property(x=>x.Purpose).CurrentValue="Tampered";
        Assert.Equal("SubmittedFactsAreImmutable",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync())).Code);db.ChangeTracker.Clear();var decision=new ApprovalDecision(r,Guid.NewGuid(),Guid.NewGuid(),true,"",now);db.Attach(decision);db.Remove(decision);
        Assert.Equal("DecisionIsImmutable",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync())).Code);
    }
    [Fact]public async Task UnknownOutcomePreservesExactIntentWithoutFollowupQueries()
    {
        await using var f=Factory().WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddScoped<IRequestService,UnknownRequestOutcome>()));using var c=Client(f);await Role(c,"Employee");var key=Guid.NewGuid().ToString();var version=Convert.ToBase64String(BitConverter.GetBytes(1L));
        var response=await Post(c,$"/requests/{Guid.NewGuid()}/cancel",("Version",version),("OperationKey",key),("Reason","Original intent"));Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal(version,Value(html,"Version"));Assert.Contains("Original intent",html);
    }
    private static NiawmsDbContext Db()=>new(new DbContextOptionsBuilder<NiawmsDbContext>().UseSqlServer("Server=invalid;Database=ModelOnly;Integrated Security=true").Options);
}
public sealed class UnknownRequestOutcome:IRequestService
{
    public Task<OperationResult> SaveAsync(SaveDraftCommand c)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<OperationResult> SubmitAsync(RequestActionCommand c)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<OperationResult> DecideAsync(RequestActionCommand c)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<OperationResult> CancelAsync(RequestActionCommand c)=>throw new RuleException("PostingOutcomeUnknown");
    public Task<NIAWMS.Application.Common.Pagination.Page<RequestRow>> ListAsync(RequestSearch s)=>throw new InvalidOperationException("No database followup");
    public Task<NIAWMS.Application.Common.Pagination.Page<RequestAsset>> AssetsAsync(string? t,int page=1)=>throw new InvalidOperationException("No database followup");
    public Task<RequestAsset> AssetAsync(Guid id)=>throw new InvalidOperationException("No database followup");
    public Task<RequestDetails> DetailsAsync(Guid id)=>throw new InvalidOperationException("No database followup");
}
