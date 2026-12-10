using NIAWMS.Application.Common.Transactions;
using NIAWMS.Web.Components.Recovery;
using NIAWMS.Web.Features.Inventory;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Controllers;
[Route("stock")]
public sealed class StockReviewController(IStockReviewService reviews,IStockService stock):Controller
{
    [HttpGet("counts")]public async Task<IActionResult> Counts(int page=1,bool pendingOnly=false,bool mine=false)
    {var s=new ReviewSearch(page,pendingOnly,mine);return View(new CountsPage(await reviews.CountsAsync(s),s,(await stock.LookupsAsync()).CanPost));}
    [HttpGet("adjustments")]public async Task<IActionResult> Adjustments(int page=1,bool pendingOnly=false,bool mine=false)
    {var s=new ReviewSearch(page,pendingOnly,mine);return View(new AdjustmentsPage(await reviews.AdjustmentsAsync(s),s,(await stock.LookupsAsync()).CanPost));}
    [HttpGet("counts/{id:guid}")]public async Task<IActionResult> Count(Guid id)=>View(new CountPage(await reviews.CountAsync(id)));
    [HttpGet("adjustments/{id:guid}")]public async Task<IActionResult> Adjustment(Guid id)=>View(new AdjustmentPage(await reviews.AdjustmentAsync(id)));
    [HttpGet("transfer")]public Task<IActionResult> Transfer(Guid? itemId,Guid? locationId,Guid? toId,Guid? relatedMovementId)=>Start("Transfer",itemId,locationId,toId,relatedMovementId);
    [HttpGet("counts/new")]public Task<IActionResult> NewCount(Guid? itemId,Guid? locationId)=>Start("NewCount",itemId,locationId,null,null);
    [HttpGet("adjustments/new")]public Task<IActionResult> NewAdjustment(Guid? itemId,Guid? locationId,Guid? relatedMovementId)=>Start("NewAdjustment",itemId,locationId,null,relatedMovementId);
    private Task<IActionResult> Start(string kind,Guid? item,Guid? location,Guid? to,Guid? related)
        =>Operation(kind,new(){ItemId=item??Guid.Empty,LocationId=location??Guid.Empty,ToId=to,RelatedMovementId=related,OperationKey=Guid.NewGuid()});
    [HttpPost("transfer")]public Task<IActionResult> Transfer(StockOperationInput input)=>PostOperation("Transfer",input);
    [HttpPost("counts/new")]public Task<IActionResult> NewCount(StockOperationInput input)=>PostOperation("NewCount",input);
    [HttpPost("adjustments/new")]public Task<IActionResult> NewAdjustment(StockOperationInput input)=>PostOperation("NewAdjustment",input);
    private async Task<IActionResult> PostOperation(string kind,StockOperationInput input)
    {
        if(kind!="NewCount"&&input.Quantity is null)ModelState.AddModelError(nameof(input.Quantity),"Enter the quantity or signed adjustment delta.");
        if(kind!="NewCount"&&string.IsNullOrWhiteSpace(input.Reason))ModelState.AddModelError(nameof(input.Reason),"Enter the reason for this operation.");
        if(kind=="Transfer"&&(input.ToId is null||input.ToId==Guid.Empty))ModelState.AddModelError(nameof(input.ToId),"Choose the destination location.");
        if(ModelState.IsValid)try
        {
            if(kind=="Transfer")
            {
                var posted=await reviews.TransferAsync(new(input.ItemId,input.LocationId,input.ToId!.Value,input.Quantity!.Value,input.Reason,input.RelatedMovementId,input.OperationKey));
                TempData["StockPosted"]="Transfer confirmed. Both legs were posted together.";
                return RedirectToAction("Movement","Stock",new{id=posted.MovementId});
            }
            var result=kind=="NewCount"?await reviews.OpenCountAsync(new(input.ItemId,input.LocationId,input.OperationKey))
                :await reviews.SubmitAdjustmentAsync(new(input.ItemId,input.LocationId,input.Quantity!.Value,input.Reason,input.RelatedMovementId,input.OperationKey));
            TempData["ReviewReceipt"]=kind=="NewCount"?"Count snapshot confirmed. Record the physical observation next.":"Adjustment proposal submitted. No stock has changed.";
            return Result(result);
        }
        catch(RuleException error) when(TransactionRecovery.CanHandle(error))
        {
            TransactionRecovery.ApplyRule(this, TransactionArea.StockReview, error, StockReviewPresentation.Error, error.Code is "InvalidQuantity" or "WholeUnitsRequired" ? "Quantity" : "");
            if(TransactionRecovery.IsUnconfirmed(error))return RetryOperation(kind,input);
        }
        catch(Exception error) when(TransactionRecovery.IsTransportFailure(error))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return RetryOperation(kind,input);
        }
        TransactionRecovery.EnsureInvalid(this);
        return await Operation(kind,input);
    }
    private async Task<IActionResult> Operation(string kind,StockOperationInput input)
    {
        var lookups=await stock.LookupsAsync(true);StockTarget? target=null;string? related=null;
        if(input.ItemId!=Guid.Empty&&input.LocationId!=Guid.Empty)try{target=await stock.TargetAsync(input.ItemId,input.LocationId);}
        catch(RuleException e)when(e.Code=="InvalidStockTarget"){ModelState.AddModelError("",StockReviewPresentation.Error(e.Code));Response.StatusCode=400;}
        if(input.RelatedMovementId is {} id)related=(await stock.MovementAsync(id)).Movement.Reference;
        if(HttpMethods.IsPost(Request.Method)&&target is null)return RetryOperation(kind,input,true);
        return View("Operation",new StockOperationPage(kind,input,lookups,target,related));
    }
    [HttpPost("counts/{id:guid}/submit")]public Task<IActionResult> SubmitCount(Guid id,ReviewActionInput input)=>CountAction(id,input,"SubmitCount");
    [HttpPost("counts/{id:guid}/cancel")]public Task<IActionResult> CancelCount(Guid id,ReviewActionInput input)=>CountAction(id,input,"CancelCount");
    [HttpPost("counts/{id:guid}/decide")]public Task<IActionResult> DecideCount(Guid id,ReviewActionInput input)=>CountAction(id,input,"DecideCount");
    private async Task<IActionResult> CountAction(Guid id,ReviewActionInput input,string action)
    {
        input.Id=id;ModelState.Remove(nameof(input.Id));
        if(action=="DecideCount"&&!ModelState.ContainsKey(nameof(input.Approve)))ModelState.AddModelError(nameof(input.Approve),"Choose approval or rejection.");
        if(action=="SubmitCount"&&input.CountedQuantity is null)ModelState.AddModelError(nameof(input.CountedQuantity),"Enter the physical count, including zero when appropriate.");
        if(ModelState.IsValid)try
        {
            var version=VersionToken.Parse(input.Version);
            var result=action switch {
                "SubmitCount"=>await reviews.SubmitCountAsync(new(id,input.CountedQuantity!.Value,input.Reason,version,input.OperationKey)),
                "CancelCount"=>await reviews.CancelCountAsync(new(id,version,input.Reason,input.OperationKey)),
                _=>await reviews.DecideCountAsync(new(id,version,input.Approve,input.Reason,input.OperationKey))};
            TempData["ReviewReceipt"]=action switch {"SubmitCount"=>"Observation submitted for independent review. No stock has changed.","CancelCount"=>"Count cancelled. No stock has changed.",_=>input.Approve?"Count approval confirmed. See the posted result below.":"Count rejection confirmed. No stock has changed."};
            return Result(result);
        }
        catch(RuleException error) when(TransactionRecovery.CanHandle(error))
        {
            TransactionRecovery.ApplyRule(this, TransactionArea.StockReview, error, StockReviewPresentation.Error, action == "SubmitCount" && (error.Code is "InvalidQuantity" or "WholeUnitsRequired") ? "CountedQuantity" : "");
            if(TransactionRecovery.IsUnconfirmed(error))return RetryAction(action,input);
        }
        catch(Exception error) when(TransactionRecovery.IsTransportFailure(error))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return RetryAction(action,input);
        }
        TransactionRecovery.EnsureInvalid(this);
        return View("Count",new CountPage(await reviews.CountAsync(id),input,action));
    }
    [HttpPost("adjustments/{id:guid}/decide")]public async Task<IActionResult> DecideAdjustment(Guid id,ReviewActionInput input)
    {
        input.Id=id;ModelState.Remove(nameof(input.Id));
        if(!ModelState.ContainsKey(nameof(input.Approve)))ModelState.AddModelError(nameof(input.Approve),"Choose approval or rejection.");
        if(ModelState.IsValid)try{var result=await reviews.DecideAdjustmentAsync(new(id,VersionToken.Parse(input.Version),input.Approve,input.Reason,input.OperationKey));TempData["ReviewReceipt"]=input.Approve?"Adjustment approval confirmed. See the posted movement below.":"Adjustment rejection confirmed. No stock has changed.";return Result(result);}
        catch(RuleException error) when(TransactionRecovery.CanHandle(error))
        {
            TransactionRecovery.ApplyRule(this, TransactionArea.StockReview, error, StockReviewPresentation.Error);
            if(TransactionRecovery.IsUnconfirmed(error))return RetryAction(nameof(DecideAdjustment),input);
        }
        catch(Exception error) when(TransactionRecovery.IsTransportFailure(error))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return RetryAction(nameof(DecideAdjustment),input);
        }
        TransactionRecovery.EnsureInvalid(this);
        return View("Adjustment",new AdjustmentPage(await reviews.AdjustmentAsync(id),input));
    }
    private IActionResult Result(OperationResult result)=>RedirectToAction(result.Kind=="Count"?nameof(Count):nameof(Adjustment),new{id=result.Id});
    private IActionResult RetryOperation(string kind,StockOperationInput input,bool rejected=false)
    {ViewData["RetryAction"]=kind;ViewData["Rejected"]=rejected;return View("RetryOperation",input);}
    private IActionResult RetryAction(string action,ReviewActionInput input)
    {ViewData["RetryAction"]=action;return View("RetryAction",input);}
}
public sealed class StockOperationInput
{
    public Guid ItemId {get;set;}public Guid LocationId {get;set;}public Guid? ToId {get;set;}
    public Guid OperationKey {get;set;}public decimal? Quantity {get;set;}
    [MaxLength(500)]public string Reason {get;set;}="";
    public Guid? RelatedMovementId {get;set;}
}
public sealed class ReviewActionInput
{
    public Guid Id {get;set;}public Guid OperationKey {get;set;}
    [Required,MaxLength(40)]public string Version {get;set;}="";
    [Required,MaxLength(500)]public string Reason {get;set;}="";
    public decimal? CountedQuantity {get;set;}
    public bool Approve {get;set;}
}

