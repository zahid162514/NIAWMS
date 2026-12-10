using NIAWMS.Web.Features.Dashboard;
using NIAWMS.Web.Features.Reporting;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Reporting;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Controllers;
[Route("reports")]
public sealed class ReportsController(IReportingQueries reports,ILogger<ReportsController> logger):Controller
{
    [HttpGet("")]public Task<IActionResult> Index()=>Read(async()=>
    {
        var summary=await reports.DashboardAsync();
        var queues=new List<DashboardQueue>();
        // Shared scoped DbContext: read sequentially; never fabricate an empty queue on failure.
        foreach(var card in DashboardPresentation.QueueCards(summary))
        {
            var page=await reports.ReadAsync(new(card.Kind,card.View,PageSize:5,Sort:DashboardPresentation.Sort(card)));
            queues.Add(new(card,page));
        }
        var stock=summary.StockPairs.HasValue?await reports.ReadAsync(new(ReportKind.Balances,PageSize:5)):null;
        return View(new DashboardPage(summary,queues,stock,DashboardWorkspace.Create(User)));
    });
    [HttpGet("table")]public Task<IActionResult> Table([FromQuery] ReportSearch search)=>Read(async()=>
    {
        if(!ModelState.IsValid)return InvalidFilters(search,"InvalidReportFilter");
        try{return View(await reports.ReadAsync(search));}
        catch(RuleException error) when(error.Code is "InvalidReportFilter" or "InvalidReportDates")
        {return InvalidFilters(search,error.Code);}
    });
    private IActionResult InvalidFilters(ReportSearch search,string code)
    {
        Response.StatusCode=400;
        return View("InvalidFilters",new ReportFilterProblem(search,code));
    }
    [HttpGet("reconciliation")]public Task<IActionResult> Reconciliation()=>Read(async()=>View(await reports.ReconcileAsync()));
    private async Task<IActionResult> Read(Func<Task<IActionResult>> query)
    {
        try{return await query();}
        catch(Exception error)when(error is System.Data.Common.DbException or TimeoutException)
        {logger.LogWarning("ReportUnavailable; correlation {Correlation}",HttpContext.TraceIdentifier);Response.StatusCode=503;return View("Unavailable");}
    }
}
