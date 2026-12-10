using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Maintenance;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Maintenance;
using NIAWMS.Infrastructure.Persistence;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;
namespace NIAWMS.Web.Tests;
public sealed class MaintenanceWorkflowTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory()=>new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static HttpClient Client(WebApplicationFactory<PreviewEntryPoint> f)=>f.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static string Value(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,"name=\""+name+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    private static async Task<HttpResponseMessage> Post(HttpClient c,string path,params(string,string)[] fields)
    {var html=await c.GetStringAsync("/preview");return await c.PostAsync(path,new FormUrlEncodedContent(fields.Select(x=>new KeyValuePair<string,string>(x.Item1,x.Item2)).Append(new("__RequestVerificationToken",Value(html,"__RequestVerificationToken")))));}
    private static async Task Role(HttpClient c,string role)=>Assert.Equal(HttpStatusCode.Redirect,(await Post(c,"/preview/role",("role",role))).StatusCode);
    private static Task<HttpResponseMessage> AssetAction(HttpClient c,SyntheticWorkspace d,Guid asset,string action,string notes="Synthetic service reason",string? key=null,string? version=null)=>Post(c,$"/maintenance/assets/{asset}/{action}",("AssetVersion",version??Convert.ToBase64String(d.Assets[asset].RowVersion)),("Notes",notes),("OperationKey",key??Guid.NewGuid().ToString()),("Outcome","Passed"),("Condition","Good"),("State","InService"),("ReporterUserId",Guid.NewGuid().ToString()));
    private static Task<HttpResponseMessage> Work(HttpClient c,SyntheticWorkspace d,Guid ticket,string action,string? outcome=null,string? key=null,string? av=null,string? tv=null)=>Post(c,$"/maintenance/tickets/{ticket}/{action}",("AssetVersion",av??Convert.ToBase64String(d.Assets[d.Tickets[ticket].AssetId].RowVersion)),("TicketVersion",tv??Convert.ToBase64String(d.Tickets[ticket].RowVersion)),("Notes","Synthetic service evidence"),("Outcome",outcome??""),("OperationKey",key??Guid.NewGuid().ToString()));
    [Fact]public async Task ReportNoteInspectCloseAndExplicitClearanceWorkAndEncodeNotes()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var asset=d.Assets.Keys.First();
        var report=await AssetAction(c,d,asset,"report","<script>synthetic defect</script>");Assert.Equal(HttpStatusCode.Redirect,report.StatusCode);var t=d.Tickets.Values.Single();Assert.Equal(FixedActor.ForRole("WarehouseOperator").UserId,t.ReporterUserId);Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[asset].ServiceStatus);
        var html=await c.GetStringAsync(report.Headers.Location);Assert.Contains("&lt;script&gt;synthetic defect&lt;/script&gt;",html);Assert.DoesNotContain("<script>synthetic defect",html);
        await Work(c,d,t.Id,"note");await Work(c,d,t.Id,"inspect","Failed");await Role(c,"WarehouseManager");Assert.Equal(HttpStatusCode.BadRequest,(await Work(c,d,t.Id,"close")).StatusCode);
        await Work(c,d,t.Id,"inspect","Passed");var key=Guid.NewGuid().ToString();var av=Convert.ToBase64String(d.Assets[asset].RowVersion);var tv=Convert.ToBase64String(d.Tickets[t.Id].RowVersion);
        var closed=await Work(c,d,t.Id,"close",key:key,av:av,tv:tv);Assert.Equal(HttpStatusCode.Redirect,closed.StatusCode);Assert.Equal(closed.Headers.Location,(await Work(c,d,t.Id,"close",key:key,av:av,tv:tv)).Headers.Location);Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[asset].ServiceStatus);
        var clearKey=Guid.NewGuid().ToString();av=Convert.ToBase64String(d.Assets[asset].RowVersion);var clear=await AssetAction(c,d,asset,"clear",key:clearKey,version:av);Assert.Equal(HttpStatusCode.Redirect,clear.StatusCode);Assert.Equal(clear.Headers.Location,(await AssetAction(c,d,asset,"clear",key:clearKey,version:av)).Headers.Location);Assert.Equal(ServiceStatus.InService,d.Assets[asset].ServiceStatus);Assert.Single(d.ServiceActions.Values,a=>a.Kind==ServiceActionKind.Cleared);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("Auditor")][InlineData("WarehouseOperator")]
    public async Task ForgedManagerStateAndRolesCannotClearCloseOrMarkExceptional(string role)
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var asset=d.Assets.Keys.First();await AssetAction(c,d,asset,"report");var t=d.Tickets.Values.Single();await Work(c,d,t.Id,"inspect","Passed");await Role(c,role);
        foreach(var action in new[]{"clear","unavailable","lost","retire"})Assert.Equal(HttpStatusCode.Forbidden,(await AssetAction(c,d,asset,action)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Work(c,d,t.Id,"close")).StatusCode);if(role!="WarehouseOperator"){Assert.Equal(HttpStatusCode.Forbidden,(await Work(c,d,t.Id,"note")).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await Work(c,d,t.Id,"inspect","Passed")).StatusCode);}Assert.Equal(TicketState.InProgress,d.Tickets[t.Id].State);Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[asset].ServiceStatus);
    }
    [Fact]public async Task UnassignedEmployeeCannotReadOrReportGlobalAssetFaultsAndGetIsReadOnly()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseOperator");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var asset=d.Assets.Keys.First();await AssetAction(c,d,asset,"report");var ticket=d.Tickets.Keys.Single();var count=d.ServiceActions.Count;
        await Role(c,"Employee");Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/maintenance/assets/{asset}")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/maintenance/tickets/{ticket}")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await AssetAction(c,d,asset,"report")).StatusCode);
        await Role(c,"Auditor");Assert.Equal(HttpStatusCode.OK,(await c.GetAsync($"/maintenance/tickets/{ticket}")).StatusCode);Assert.Equal(count,d.ServiceActions.Count);Assert.DoesNotContain("Report fault &amp; hold service",await c.GetStringAsync($"/maintenance/assets/{asset}"));
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync($"/maintenance/assets/{asset}/report",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
    }
    [Fact]public async Task FailedAndStaleFormsRetainTheirOriginalKeyAndVersions()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseManager");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var asset=d.Assets.Keys.First();await AssetAction(c,d,asset,"report");var t=d.Tickets.Values.Single();var av=Convert.ToBase64String(d.Assets[asset].RowVersion);var tv=Convert.ToBase64String(t.RowVersion);await Work(c,d,t.Id,"inspect","Passed");var key=Guid.NewGuid().ToString();
        var stale=await Work(c,d,t.Id,"note",key:key,av:av,tv:tv);Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);var html=await stale.Content.ReadAsStringAsync();Assert.Contains(key,html);Assert.Contains(av,html);Assert.Contains(tv,html);Assert.Contains("Original attempted action",html);Assert.DoesNotContain("data-maintenance-action=",html);Assert.Equal(InspectionOutcome.Passed,d.Tickets[t.Id].LastInspection);
    }
    [Fact]public async Task LifecycleReflectsInspectionInvalidationAndSeparateClearance()
    {
        await using var f=Factory();using var c=Client(f);await Role(c,"WarehouseManager");var d=f.Services.GetRequiredService<SyntheticWorkspace>();var asset=d.Assets.Keys.First();
        var report=await AssetAction(c,d,asset,"report");Assert.Equal(HttpStatusCode.Redirect,report.StatusCode);var t=d.Tickets.Values.Single();
        var html=await c.GetStringAsync(report.Headers.Location);Assert.Contains("Fault report confirmed",html);Assert.Contains("Fresh inspection required",html);
        Assert.Equal(HttpStatusCode.Redirect,(await Work(c,d,t.Id,"inspect","Passed")).StatusCode);
        html=await c.GetStringAsync($"/maintenance/tickets/{t.Id}");Assert.Contains("Ready for manager review",html);Assert.Contains("data-maintenance-action=\"Close\"",html);
        Assert.Equal(HttpStatusCode.Redirect,(await Work(c,d,t.Id,"note")).StatusCode);
        html=await c.GetStringAsync($"/maintenance/tickets/{t.Id}");Assert.Contains("Fresh inspection required",html);Assert.DoesNotContain("data-maintenance-action=\"Close\"",html);
        await Work(c,d,t.Id,"inspect","Passed");Assert.Equal(HttpStatusCode.Redirect,(await Work(c,d,t.Id,"close")).StatusCode);
        html=await c.GetStringAsync($"/maintenance/tickets/{t.Id}");Assert.Contains("Fault closure recorded",html);Assert.DoesNotContain("data-maintenance-action=",html);Assert.Equal(ServiceStatus.UnderMaintenance,d.Assets[asset].ServiceStatus);
    }
    [Fact]public void SqlScopeProjectionAndNullSafeInspectionConstraintsArePreparedOffline()
    {
        using var db=Db();var scope=new MaintenanceScope(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),false,true);var sql=MaintenanceStore.Rows(db,new(),scope).OrderByDescending(t=>t.ReportedUtc).ThenByDescending(t=>t.Id).Take(25).ToQueryString();Assert.Contains("ReportedCustodyId",sql);Assert.Contains("SourceReturnId",sql);Assert.Contains("ORDER BY",sql);var script=db.Database.GenerateCreateScript();Assert.Contains("CK_ServiceAction_Shape",script);Assert.Contains("[LastInspection] IS NOT NULL",script);Assert.Contains("[ObservedCondition] IS NOT NULL",script);Assert.Contains("CK_Ticket_Closure",script);
    }
    [Fact]public async Task ClosedTicketAndServiceEvidenceCannotBeModifiedBeforeSqlAccess()
    {
        using var db=Db();var t=new MaintenanceTicket(Guid.NewGuid(),Guid.NewGuid(),"Synthetic",null,DateTimeOffset.UtcNow);t.Inspect(InspectionOutcome.Passed,DateTimeOffset.UtcNow);t.Close(Guid.NewGuid(),DateTimeOffset.UtcNow);db.Attach(t);db.Entry(t).Property(t=>t.State).CurrentValue=TicketState.InProgress;
        Assert.Equal("FaultHistoryIsImmutable",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync())).Code);
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task UnknownOutcomeKeepsExactIntentAndDoesNotQueryAgain(bool ticket)
    {
        await using var f=Factory().WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddScoped<IMaintenanceService,UnknownMaintenanceOutcome>()));using var c=Client(f);await Role(c,"WarehouseManager");var id=Guid.NewGuid();var key=Guid.NewGuid().ToString();var v=Convert.ToBase64String(BitConverter.GetBytes(1L));var response=await Post(c,ticket?$"/maintenance/tickets/{id}/inspect":$"/maintenance/assets/{id}/clear",("Notes","Original synthetic evidence"),("AssetVersion",v),("TicketVersion",v),("Outcome","Passed"),("Condition","Good"),("OperationKey",key));
        Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Equal(key,Value(html,"OperationKey"));Assert.Equal(v,Value(html,"AssetVersion"));Assert.Contains("Original synthetic evidence",html);
    }
    private static NiawmsDbContext Db()=>new(new DbContextOptionsBuilder<NiawmsDbContext>().UseSqlServer("Server=invalid;Database=ModelOnly;Integrated Security=true").Options);
}
public sealed class UnknownMaintenanceOutcome:IMaintenanceService
{
    private static Task<OperationResult> Unknown()=>throw new RuleException("PostingOutcomeUnknown");
    public Task<OperationResult> ReportAsync(ReportFaultCommand c)=>Unknown();public Task<OperationResult> NoteAsync(FaultWorkCommand c)=>Unknown();public Task<OperationResult> InspectAsync(FaultWorkCommand c)=>Unknown();public Task<OperationResult> CloseAsync(FaultWorkCommand c)=>Unknown();
    public Task<OperationResult> ClearAsync(AssetServiceCommand c)=>Unknown();public Task<OperationResult> UnavailableAsync(AssetServiceCommand c)=>Unknown();public Task<OperationResult> LostAsync(AssetServiceCommand c)=>Unknown();public Task<OperationResult> RetireAsync(AssetServiceCommand c)=>Unknown();
    public Task<Page<FaultRow>> ListAsync(FaultSearch s)=>throw new InvalidOperationException("No followup query");public Task<MaintenanceAsset> AssetAsync(Guid id)=>throw new InvalidOperationException("No followup query");public Task<FaultDetails> TicketAsync(Guid id)=>throw new InvalidOperationException("No followup query");
}
