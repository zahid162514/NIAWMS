using NIAWMS.Web.Components.Recovery;
using NIAWMS.Web.Features.Maintenance;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Controllers;
[Route("maintenance")]
public sealed class MaintenanceController(IMaintenanceService maintenance,ICatalogService catalog,ILogger<MaintenanceController> logger):Controller
{
    [HttpGet("")]public async Task<IActionResult> Index(int page=1,bool includeClosed=false,Guid? assetId=null)
    {var search=new FaultSearch(page,includeClosed,assetId);return View(new FaultsPage(await maintenance.ListAsync(search),search));}
    [HttpGet("find")]public async Task<IActionResult> Find(){await maintenance.ListAsync(new());return View(new CustodyLookupInput());}
    [HttpGet("lookup")]public async Task<IActionResult> Lookup(CustodyLookupInput input)
    {
        if(ModelState.IsValid)try{var id=await catalog.ResolveTagAsync(input.Tag);await maintenance.AssetAsync(id);return RedirectToAction(nameof(Asset),new{id});}
        catch(RuleException e)when(e.Code is "NotFound" or "InvalidCode"){ModelState.AddModelError(nameof(input.Tag),"No service record is available to you for this tag. Use your fault or custody list.");Response.StatusCode=404;}
        if(Response.StatusCode<400)Response.StatusCode=400;return View("Find",input);
    }
    [HttpGet("assets/{id:guid}")]public async Task<IActionResult> Asset(Guid id)=>await AssetPage(id);
    private async Task<IActionResult> AssetPage(Guid id,MaintenanceInput? input=null,string? action=null)=>View("Asset",new MaintenanceAssetPage(await maintenance.AssetAsync(id),await maintenance.ListAsync(new(IncludeClosed:true,AssetId:id)),input,action));
    [HttpGet("tickets/{id:guid}")]public async Task<IActionResult> Ticket(Guid id)=>View(new FaultPage(await maintenance.TicketAsync(id)));
    [HttpPost("assets/{id:guid}/report")]public Task<IActionResult> Report(Guid id,MaintenanceInput input)=>AssetAction(id,input,"Report");
    [HttpPost("assets/{id:guid}/clear")]public Task<IActionResult> Clear(Guid id,MaintenanceInput input)=>AssetAction(id,input,"Clear");
    [HttpPost("assets/{id:guid}/unavailable")]public Task<IActionResult> Unavailable(Guid id,MaintenanceInput input)=>AssetAction(id,input,"Unavailable");
    [HttpPost("assets/{id:guid}/lost")]public Task<IActionResult> Lost(Guid id,MaintenanceInput input)=>AssetAction(id,input,"Lost");
    [HttpPost("assets/{id:guid}/retire")]public Task<IActionResult> Retire(Guid id,MaintenanceInput input)=>AssetAction(id,input,"Retire");
    private async Task<IActionResult> AssetAction(Guid id,MaintenanceInput input,string action)
    {
        if(action=="Clear"){
            if(input.Outcome is null)ModelState.AddModelError("Outcome","Choose an inspection outcome.");
            if(input.Condition is null)ModelState.AddModelError("Condition","Choose the observed condition.");
        }
        if(ModelState.IsValid)try
        {
            var version=VersionToken.Parse(input.AssetVersion);var c=new AssetServiceCommand(id,input.Notes,version,input.OperationKey,input.Outcome,input.Condition);
            var result=action switch{"Report"=>await maintenance.ReportAsync(new(id,input.Notes,version,input.OperationKey)),"Clear"=>await maintenance.ClearAsync(c),"Unavailable"=>await maintenance.UnavailableAsync(c),"Lost"=>await maintenance.LostAsync(c),_=>await maintenance.RetireAsync(c)};
            TempData["MaintenanceReceipt"]=MaintenancePresentation.Receipt(action);
            return RedirectToAction(result.Kind=="MaintenanceTicket"?nameof(Ticket):nameof(Asset),new{id=result.Id});
        }
        catch(RuleException e) when(TransactionRecovery.CanHandle(e))
        {
            logger.LogWarning("Rejected maintenance action {Code}; correlation {Correlation}",e.Code,HttpContext.TraceIdentifier);
            TransactionRecovery.ApplyRule(this, TransactionArea.Maintenance, e, MaintenancePresentation.Error);
            if(TransactionRecovery.IsUnconfirmed(e))return View("Retry",new MaintenanceRetry(id,action,input));
        }
        catch(Exception e) when(TransactionRecovery.IsTransportFailure(e))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return View("Retry",new MaintenanceRetry(id,action,input));
        }
        TransactionRecovery.EnsureInvalid(this);
        return await AssetPage(id,input,action);
    }
    [HttpPost("tickets/{id:guid}/note")]public Task<IActionResult> Note(Guid id,MaintenanceInput input)=>TicketAction(id,input,"Note");
    [HttpPost("tickets/{id:guid}/inspect")]public Task<IActionResult> Inspect(Guid id,MaintenanceInput input)=>TicketAction(id,input,"Inspect");
    [HttpPost("tickets/{id:guid}/close")]public Task<IActionResult> Close(Guid id,MaintenanceInput input)=>TicketAction(id,input,"Close");
    private async Task<IActionResult> TicketAction(Guid id,MaintenanceInput input,string action)
    {
        if(action=="Inspect"&&input.Outcome is null)ModelState.AddModelError("Outcome","Choose an inspection outcome.");
        if(ModelState.IsValid)try
        {
            var c=new FaultWorkCommand(id,input.Notes,input.Outcome,VersionToken.Parse(input.TicketVersion??""),VersionToken.Parse(input.AssetVersion),input.OperationKey);
            var result=action=="Note"?await maintenance.NoteAsync(c):action=="Inspect"?await maintenance.InspectAsync(c):await maintenance.CloseAsync(c);
            TempData["MaintenanceReceipt"]=MaintenancePresentation.Receipt(action);
            return RedirectToAction(nameof(Ticket),new{id=result.Id});
        }
        catch(RuleException e) when(TransactionRecovery.CanHandle(e))
        {
            logger.LogWarning("Rejected maintenance action {Code}; correlation {Correlation}",e.Code,HttpContext.TraceIdentifier);
            TransactionRecovery.ApplyRule(this, TransactionArea.Maintenance, e, MaintenancePresentation.Error);
            if(TransactionRecovery.IsUnconfirmed(e))return View("Retry",new MaintenanceRetry(id,action,input));
        }
        catch(Exception e) when(TransactionRecovery.IsTransportFailure(e))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return View("Retry",new MaintenanceRetry(id,action,input));
        }
        TransactionRecovery.EnsureInvalid(this);
        return View("Ticket",new FaultPage(await maintenance.TicketAsync(id),input,action));
    }
}
public sealed class MaintenanceInput
{
    [Required,MaxLength(500)]public string Notes {get;set;}="";
    [Required,MaxLength(40)]public string AssetVersion {get;set;}="";
    [MaxLength(40)]public string? TicketVersion {get;set;}
    public InspectionOutcome? Outcome {get;set;}
    public AssetCondition? Condition {get;set;}
    public Guid OperationKey {get;set;}
}
