using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Reporting;

using NIAWMS.Domain.Import;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;
using NIAWMS.Infrastructure.Reporting;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;
using NIAWMS.Web.Operations;
namespace NIAWMS.Web.Tests;
public sealed class ReportWorkflowTests
{
    private static WebApplicationFactory<PreviewEntryPoint> Factory()=>new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
    private static async Task Role(HttpClient c,string role)
    {
        var html=await c.GetStringAsync("/preview");var token=WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
        Assert.Equal(HttpStatusCode.Redirect,(await c.PostAsync("/preview/role",new FormUrlEncodedContent(new Dictionary<string,string>{{"role",role},{"__RequestVerificationToken",token}}))).StatusCode);
    }
    [Theory][InlineData("Employee")][InlineData("DepartmentManager")][InlineData("WarehouseOperator")][InlineData("WarehouseManager")][InlineData("Auditor")]
    public async Task DashboardAndCoreReportsRenderWithoutJavascriptAndNoMutation(string role)
    {
        await using var f=Factory();using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,role);var d=f.Services.GetRequiredService<SyntheticWorkspace>();
        var dashboard=await c.GetStringAsync("/reports");Assert.Contains("<h1>Dashboard</h1>",dashboard);Assert.Contains(role is "WarehouseManager" or "WarehouseOperator"?"Approved requests":role=="DepartmentManager"?"Department decisions":"Available equipment",dashboard);Assert.Contains("Dhaka",dashboard);Assert.Contains("kind=Assets",dashboard);
        foreach(var kind in new[]{"Assets","Assignments","Requests"})Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/reports/table?kind="+kind)).StatusCode);
        foreach(var kind in new[]{"Balances","Movements"})Assert.Equal(role is "Employee" or "DepartmentManager"?HttpStatusCode.Forbidden:HttpStatusCode.OK,(await c.GetAsync("/reports/table?kind="+kind)).StatusCode);
        foreach(var route in new[]{"/reports/table?kind=Audit","/reports/reconciliation"})Assert.Equal(role is "WarehouseManager" or "Auditor"?HttpStatusCode.OK:HttpStatusCode.Forbidden,(await c.GetAsync(route)).StatusCode);
        Assert.Contains("Up to five matching records",dashboard);
        Assert.Contains("Work queues",dashboard);Assert.Contains("queue-Assignments-Overdue",dashboard);Assert.Contains("queue-Assignments-Open",dashboard);
        Assert.Equal(role is "WarehouseManager" or "WarehouseOperator",dashboard.Contains("queue-Requests-Approved"));
        Assert.Equal(role=="DepartmentManager",dashboard.Contains("queue-Requests-Pending"));
        Assert.Equal(role is "WarehouseManager" or "WarehouseOperator",dashboard.Contains("queue-Assets-Service"));
        Assert.DoesNotContain("report-card--featured",dashboard);
        Assert.Equal(role is "Employee" or "DepartmentManager",!dashboard.Contains("Stock by item &amp; location"));
        Assert.Empty(d.Audit);Assert.Empty(d.Receipts);Assert.Empty(d.ImportBatches);
    }
    [Fact]public async Task ReportPaginationAndInvalidFiltersHaveRecoverableMarkup()
    {
        await using var f=Factory();using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,"WarehouseManager");
        var html=await c.GetStringAsync("/reports/table?kind=Assets&view=All&sort=newest&pageSize=1");
        Assert.Contains("Rows per page",html);Assert.Contains("directory-pagination",html);Assert.Contains("aria-current=\"page\"",html);
        Assert.Contains("pageSize=1",html);Assert.Contains("sort=newest",html);
        var outside=await c.GetStringAsync("/reports/table?kind=Assets&page=9999");Assert.Contains("No records on this page",outside);Assert.Contains("First page",outside);
        var invalid=await c.GetAsync("/reports/table?kind=Movements&from=2026-11-25&to=2026-11-24");Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        Assert.Contains("Reset report filters",await invalid.Content.ReadAsStringAsync());
    }
    [Fact]public async Task ReportColumnsAndPrintContextReflectTheAuthorizedProjection()
    {
        await using var f=Factory();using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,"WarehouseManager");
        var assets=await c.GetStringAsync("/reports/table?kind=Assets&term=CAM&sort=name&pageSize=10");
        Assert.Contains("Asset tag",assets);Assert.Contains("Catalog item",assets);Assert.Contains("Service status",assets);Assert.Contains("Updated (Dhaka)",assets);
        Assert.Contains("Print current page",assets);Assert.Contains("not a full export",assets);Assert.Contains("Matching rows",assets);Assert.Contains("Report categories",assets);
        var movements=await c.GetStringAsync("/reports/table?kind=Movements&from=2026-11-01&to=2026-11-27");
        Assert.Equal("Movement reference",NIAWMS.Web.Features.Reporting.ReportPresentation.Columns(ReportKind.Movements).Detail);
        Assert.Equal("Posted (Dhaka)",NIAWMS.Web.Features.Reporting.ReportPresentation.Columns(ReportKind.Movements).Time);
        Assert.Contains("Immutable movement lines",movements);Assert.Contains("End date is excluded",movements);
        Assert.Contains("2026-11-01",movements);Assert.Contains("2026-11-27",movements);
    }
    [Fact]public async Task EmployeeReportNavigationDoesNotOfferStockOrAuditCategories()
    {
        await using var f=Factory();using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,"Employee");
        var html=await c.GetStringAsync("/reports/table?kind=Assets");
        var navigation=Regex.Match(html,"<nav class=\"report-navigation[^>]*>.*?</nav>",RegexOptions.Singleline).Value;
        Assert.NotEmpty(navigation);Assert.Contains("kind=Assignments",navigation);Assert.Contains("kind=Requests",navigation);
        Assert.DoesNotContain("kind=Balances",navigation);Assert.DoesNotContain("kind=Audit",navigation);Assert.DoesNotContain("Consistency checkpoint",navigation);
    }
    [Fact]public async Task FiltersAreValidatedAndDynamicTextIsEncoded()
    {
        await using var f=Factory();using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,"WarehouseManager");
        var d=f.Services.GetRequiredService<SyntheticWorkspace>();d.Stage(Guid.NewGuid(),"<script>bad</script>","Asset",d.Assets.Keys.First(),"<svg/onload=alert(1)>");
        var html=await c.GetStringAsync("/reports/table?kind=Audit&sort=newest");Assert.Contains("&lt;script&gt;bad&lt;/script&gt;",html);Assert.DoesNotContain("<script>bad",html);Assert.Contains("&lt;svg",html);
        foreach(var query in new[]{"kind=999","kind=Assets&view=Overdue","sort=SQL","kind=Movements&from=2020-01-01&to=2026-01-01","from=invalid"})Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync("/reports/table?"+query)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed,(await c.PostAsync("/reports/table",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
    }
    [Theory][InlineData(ReportKind.Assets,ReportView.Available)][InlineData(ReportKind.Assets,ReportView.Service)][InlineData(ReportKind.Assignments,ReportView.Overdue)][InlineData(ReportKind.Requests,ReportView.Approved)][InlineData(ReportKind.Balances,ReportView.Zero)][InlineData(ReportKind.Movements,ReportView.All)][InlineData(ReportKind.Audit,ReportView.All)][InlineData(ReportKind.AssetHistory,ReportView.All)]
    public void ProductionQueriesTranslateOfflineWithBoundedStablePaging(ReportKind kind,ReportView view)
    {
        using var db=Db();var q=ReportingQueries.Normalize(new(kind,view,Term:"synthetic",AssetId:Guid.NewGuid()),DateTimeOffset.UtcNow);var scope=new ReportScope(new(Guid.NewGuid(),Guid.NewGuid(),false,true),true,true,true,false);
        var sql=SqlReportStore.Ordered(SqlReportStore.Rows(db,q,scope),"newest").Skip(25).Take(25).ToQueryString();Assert.Contains("ORDER BY",sql);Assert.Contains("OFFSET",sql);Assert.Contains("FETCH NEXT",sql);
        if(kind==ReportKind.Assignments){Assert.Contains("DepartmentIdAtIssue",sql);Assert.Contains("ClosedAtUtc",sql);Assert.Contains("DueAtUtc",sql);}
        if(kind==ReportKind.Requests)Assert.Contains("SubmittedAtUtc",sql);
        if(kind==ReportKind.Assets&&view==ReportView.Available){Assert.Contains("NOT EXISTS",sql);Assert.Contains("MaintenanceTickets",sql);Assert.Contains("AssetCustodies",sql);}
    }
    [Fact]public async Task ImportProvenanceSchemaAndImmutabilityArePreparedWithoutSql()
    {
        using var db=Db();var script=db.Database.GenerateCreateScript();Assert.Contains("UX_ImportRow_Source_Type_Key",script);Assert.Contains("CK_ImportBatch_State",script);Assert.Contains("CK_ImportRow_Result",script);
        var row=new ImportRow(Guid.NewGuid(),"PILOT",ImportType.Assets,"ONE",new('A',64),Guid.NewGuid(),"Asset",null,Guid.NewGuid(),DateTimeOffset.UtcNow);db.Attach(row);db.Remove(row);
        Assert.Equal("ImportProvenanceIsImmutable",(await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync())).Code);
    }
    [Theory][InlineData("--actor")][InlineData("--password")][InlineData("--token")][InlineData("--connection")]
    public void OperatorArgumentsRejectIdentitySecretsAndConnectionOverrides(string flag)
    {Assert.Throws<RuleException>(()=>PilotImportOptions.Parse(["--pilot-import","assets","--file","synthetic.csv","--source","PILOT",flag,"sensitive"]));}
    [Fact]public void OperatorArgumentsRequireOpeningDateAndExplicitApply()
    {
        var options=PilotImportOptions.Parse(["--pilot-import","assets","--file","synthetic.csv","--source","PILOT"]);Assert.False(options.Apply);
        Assert.Throws<RuleException>(()=>PilotImportOptions.Parse(["--pilot-import","opening-stock","--file","synthetic.csv","--source","PILOT"]));
        Assert.Throws<RuleException>(()=>PilotImportOptions.Parse(["--pilot-import","assets","--file","synthetic.csv","--source","PILOT","--apply","--apply"]));
    }

    [Fact]public async Task AuditSeparatesActorAndRecordAndRetainsEncodedFullDetails()
    {
        await using var f=Factory();using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,"WarehouseManager");
        var d=f.Services.GetRequiredService<SyntheticWorkspace>();var actor=Guid.NewGuid();var record=d.Assets.Keys.First();
        d.Stage(actor,"AssetHeldForFault","Asset",record,"Synthetic <inspection> "+new string('x',480));
        var html=await c.GetStringAsync("/reports/table?kind=Audit&sort=newest");
        Assert.Contains("Asset held for fault",html);Assert.Contains("<summary>Full details</summary>",html);
        Assert.Contains(actor.ToString(),html);Assert.Contains(record.ToString(),html);
        Assert.Contains("Synthetic &lt;inspection&gt;",html);Assert.DoesNotContain("Synthetic <inspection>",html);
        Assert.DoesNotContain("<th scope=\"col\">Quantity</th>",html);
        Assert.DoesNotContain(" · actor ",html);
        Assert.Single(d.Audit);Assert.Empty(d.Receipts);
    }
    [Fact]public async Task EquipmentReportOmitsStockColumnsAndKeepsRecordLinks()
    {
        await using var f=Factory();using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,"Employee");
        var html=await c.GetStringAsync("/reports/table?kind=Assets");
        Assert.Contains("/assets/",html);Assert.Contains("CAM-001",html);
        Assert.DoesNotContain("<th scope=\"col\">Quantity</th>",html);
        Assert.DoesNotContain("<th scope=\"col\">Balance</th>",html);
    }
    [Fact]public async Task UnavailableDashboardWorklistIsNeverReportedAsAnEmptyQueue()
    {
        await using var f=Factory().WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddScoped<IReportingQueries,UnavailableWorklistQueries>()));
        using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,"Employee");
        var response=await c.GetAsync("/reports");Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);
        var html=await response.Content.ReadAsStringAsync();Assert.Contains("Could not load this report",html);Assert.DoesNotContain("No matching records",html);
    }
    private static NiawmsDbContext Db()=>new(new DbContextOptionsBuilder<NiawmsDbContext>().UseSqlServer("Server=not-used;Database=OfflineShape;Integrated Security=true;Encrypt=true").Options);
    [Fact]public async Task FailedQueriesDisplayUnavailableInsteadOfZeroMetrics()
    {
        await using var f=Factory().WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddScoped<IReportingQueries,UnavailableReportQueries>()));using var c=f.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false});await Role(c,"WarehouseManager");
        foreach(var route in new[]{"/reports","/reports/table?kind=Assets","/reports/reconciliation"}){var response=await c.GetAsync(route);Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Contains("Could not load this report",html);Assert.DoesNotContain("No mismatches found",html);Assert.DoesNotContain("0 visible records",html);}
    }
}
public sealed class UnavailableReportQueries:IReportingQueries
{
    public Task<ReportPage> ReadAsync(ReportSearch search)=>throw new TimeoutException("Synthetic report timeout");
    public Task<Dashboard> DashboardAsync()=>throw new TimeoutException("Synthetic report timeout");
    public Task<Reconciliation> ReconcileAsync()=>throw new TimeoutException("Synthetic report timeout");
}
public sealed class UnavailableWorklistQueries:IReportingQueries
{
    public Task<ReportPage> ReadAsync(ReportSearch search)=>throw new TimeoutException("Synthetic worklist timeout");
    public Task<Dashboard> DashboardAsync()=>Task.FromResult(new Dashboard(DateTimeOffset.UtcNow,[new("Your open custody",1,ReportKind.Assignments,ReportView.Open,"assignments")],null,null,false,false));
    public Task<Reconciliation> ReconcileAsync()=>throw new NotSupportedException();
}
