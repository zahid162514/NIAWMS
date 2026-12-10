using NIAWMS.Application.Requests;
using NIAWMS.Web.Components.Recovery;
using NIAWMS.Web.Features.Requests;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Controllers;
[Route("requests")]
public sealed class RequestsController(IRequestService requests):Controller
{
    [HttpGet("")]public async Task<IActionResult> Index(int page=1,bool mine=true)=>View(new RequestsPage(await requests.ListAsync(new(page,mine)),new(page,mine)));
    [HttpGet("queue")]public async Task<IActionResult> Queue(int page=1)=>View("Index",new RequestsPage(await requests.ListAsync(new(page,false,true)),new(page,false,true)));
    [HttpGet("{id:guid}")]public async Task<IActionResult> Details(Guid id)
    {
        var data=await requests.DetailsAsync(id);
        var receipt=TempData["RequestReceipt"] as string;
        return View(new RequestDetailPage(data,Receipt:receipt?.StartsWith(id.ToString("D")+"|",StringComparison.Ordinal)==true?receipt[(id.ToString("D").Length+1)..]:null));
    }
    [HttpGet("new")]public async Task<IActionResult> New(Guid? assetId,string? term,int page=1)
        =>await Draft(new(){AssetId=assetId??Guid.Empty,OperationKey=Guid.NewGuid()},term,page);
    [HttpGet("{id:guid}/edit")]public async Task<IActionResult> Edit(Guid id,string? term,int page=1)
    {
        var d=await requests.DetailsAsync(id);if(!d.CanEdit)throw new RuleException("InvalidRequestState");var r=d.Request;
        return await Draft(new(){Id=id,AssetId=r.AssetId,Purpose=r.Purpose,From=RequestPresentation.InputTime(r.RequiredFromUtc),Due=RequestPresentation.InputTime(r.ExpectedReturnUtc),Version=Convert.ToBase64String(r.RowVersion),OperationKey=Guid.NewGuid()},term,page,d.Asset);
    }
    // Read-only picker endpoint: the application service still enforces request-create scope and MFA.
    [HttpGet("asset-options")]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> AssetOptions(string? term,int page=1)
    {
        var assets=await requests.AssetsAsync(term,page);
        return Json(new { rows=assets.Rows.Select(a=>new { id=a.Id, label=a.Tag+" · "+a.Item, detail=a.Make+" "+a.Model }),
            total=assets.Total, page=assets.Number, pages=assets.Pages });
    }
    // Native fallback for searching without JavaScript. Never save, submit or replace the version/key.
    [HttpPost("search-draft")]
    public async Task<IActionResult> SearchDraft(RequestDraftInput input,string? term,int page=1)
    {
        ModelState.Clear(); // Incomplete fields are allowed during search; Save still validates them.
        try
        {
            if(input.Id is {} id && !(await requests.DetailsAsync(id)).CanEdit)throw new RuleException("InvalidRequestState");
            return await Draft(input,term,page);
        }
        catch(Exception e)when(e is System.Data.Common.DbException or TimeoutException)
        {
            Response.StatusCode=503;
            return View("Draft",new RequestDraftPage(input,new([],0,1),term,
                input.AssetId==Guid.Empty?null:"Previously selected equipment (search unavailable)",true));
        }
    }
    private async Task<IActionResult> Draft(RequestDraftInput input,string? term=null,int page=1,string? selected=null)
    {
        var assets=await requests.AssetsAsync(term,page);
        if(input.AssetId!=Guid.Empty&&selected is null)try {var a=await requests.AssetAsync(input.AssetId);selected=a.Tag+" · "+a.Item;}
        catch(RuleException e)when(e.Code=="InvalidRequestAsset"){selected="Selected asset is no longer eligible. Choose another.";}
        return View("Draft",new RequestDraftPage(input,assets,term,selected));
    }
    [HttpPost("save")]public async Task<IActionResult> Save(RequestDraftInput input)
    {
        if(input.AssetId==Guid.Empty)ModelState.AddModelError(nameof(input.AssetId),"Choose an equipment asset.");
        if(ModelState.IsValid)try
        {
            var result=await requests.SaveAsync(new(input.Id,input.AssetId,input.Purpose,RequestPresentation.Parse(input.From),RequestPresentation.Parse(input.Due),
                input.Id is null?[]:VersionToken.Parse(input.Version??""),input.OperationKey));
            TempData["RequestReceipt"]=$"{result.Id:D}|Draft save confirmed";
            return RedirectToAction(nameof(Details),new{id=result.Id});
        }
        catch(RuleException e) when(TransactionRecovery.CanHandle(e))
        {
            TransactionRecovery.ApplyRule(this, TransactionArea.Requests, e, RequestPresentation.Error);
            if(TransactionRecovery.IsUnconfirmed(e))return Retry("Save",input.Id,input,null);
        }
        catch(Exception e) when(TransactionRecovery.IsTransportFailure(e))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return Retry("Save",input.Id,input,null);
        }
        TransactionRecovery.EnsureInvalid(this);
        return await Draft(input);
    }
    [HttpPost("{id:guid}/submit")]public Task<IActionResult> Submit(Guid id,RequestActionInput input)=>Act(id,input,"Submit");
    [HttpPost("{id:guid}/decide")]public Task<IActionResult> Decide(Guid id,RequestActionInput input)=>Act(id,input,"Decide");
    [HttpPost("{id:guid}/cancel")]public Task<IActionResult> Cancel(Guid id,RequestActionInput input)=>Act(id,input,"Cancel");
    private async Task<IActionResult> Act(Guid id,RequestActionInput input,string action)
    {
        if(ModelState.IsValid)try
        {
            if(action=="Decide"&&input.Approve is null)throw new RuleException("InvalidDecision");
            var command=new RequestActionCommand(id,VersionToken.Parse(input.Version),input.OperationKey,input.Reason??"",input.Approve??false);
            var result=action=="Submit"?await requests.SubmitAsync(command):action=="Cancel"?await requests.CancelAsync(command):await requests.DecideAsync(command);
            TempData["RequestReceipt"]=$"{result.Id:D}|{RequestPresentation.ActionLabel(action,input.Approve)} — confirmed";
            return RedirectToAction(nameof(Details),new{id=result.Id});
        }
        catch(RuleException e) when(TransactionRecovery.CanHandle(e))
        {
            TransactionRecovery.ApplyRule(this, TransactionArea.Requests, e, RequestPresentation.Error);
            if(TransactionRecovery.IsUnconfirmed(e))return Retry(action,id,null,input);
            if(e.Code=="InvalidDecision")ModelState.AddModelError(nameof(input.Approve),"Choose approval or rejection.");
            if(e.Code=="InvalidRequestText"&&action!="Submit")ModelState.AddModelError(nameof(input.Reason),"Enter a valid reason; rejection and cancellation require one.");
        }
        catch(Exception e) when(TransactionRecovery.IsTransportFailure(e))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return Retry(action,id,null,input);
        }
        TransactionRecovery.EnsureInvalid(this);
        return View("Details",new RequestDetailPage(await requests.DetailsAsync(id),input,action));
    }
    private IActionResult Retry(string action,Guid? id,RequestDraftInput? draft,RequestActionInput? input)=>View("Retry",new RequestRetry(action,id,draft,input));
}
public sealed class RequestDraftInput
{
    public Guid? Id {get;set;}
    public Guid AssetId {get;set;}
    [Required,MaxLength(500)]public string Purpose {get;set;}="";
    [Required,MaxLength(20)]public string From {get;set;}="";
    [Required,MaxLength(20)]public string Due {get;set;}="";
    [MaxLength(40)]public string? Version {get;set;}="";
    public Guid OperationKey {get;set;}
}
public sealed class RequestActionInput
{
    [Required,MaxLength(40)]public string Version {get;set;}="";
    public Guid OperationKey {get;set;}
    [MaxLength(500)]public string? Reason {get;set;}="";
    public bool? Approve {get;set;}
}
