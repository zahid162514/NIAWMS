using NIAWMS.Web.Components.Recovery;
using NIAWMS.Web.Features.Inventory;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Organization;


namespace NIAWMS.Web.Controllers;

[Route("stock")]
public sealed class StockController(IStockService stock,NIAWMS.Application.Common.Abstractions.IClock clock):Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(string? term,Guid? locationId,bool hideZero=false,int page=1)
    {
        var search=new StockSearch(term,locationId,hideZero,page);
        return View(new StockIndexPage(await stock.BalancesAsync(search),search,await stock.LookupsAsync()));
    }
    [HttpGet("movements")] public async Task<IActionResult> Movements(Guid? itemId,Guid? locationId,int page=1)
    {
        var search=new MovementSearch(itemId,locationId,page);
        return View(new MovementIndexPage(await stock.MovementsAsync(search),search));
    }
    [HttpGet("movements/{id:guid}")] public async Task<IActionResult> Movement(Guid id)=>View(await stock.MovementAsync(id));
    [HttpGet("balance-preview")]
    [ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> BalancePreview(Guid itemId,Guid locationId)
    {
        // TargetAsync enforces stock posting permission and MFA, even on a read.
        try
        {
            var target=await stock.TargetAsync(itemId,locationId);
            return Json(new { balance=StockPayload.Number(target.Balance), unit=target.Item.Unit });
        }
        catch(RuleException error)when(error.Code=="InvalidStockTarget")
        {return BadRequest(new {message="This item or location is not available for posting."});}
    }
    [HttpGet("receive")] public Task<IActionResult> Receive(Guid? itemId,Guid? locationId)=>Start(false,itemId,locationId);
    [HttpGet("issue")] public Task<IActionResult> Issue(Guid? itemId,Guid? locationId)=>Start(true,itemId,locationId);
    private async Task<IActionResult> Start(bool issue,Guid? itemId,Guid? locationId)
    {
        var input=new StockPostInput{OperationKey=Guid.NewGuid(),ItemId=itemId??Guid.Empty,LocationId=locationId??Guid.Empty,
            BusinessDate=DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddHours(6))};
        return await Form(input,issue);
    }
    [HttpPost("receive")] public Task<IActionResult> Receive(StockPostInput input)=>Post(input,false);
    [HttpPost("issue")] public Task<IActionResult> Issue(StockPostInput input)=>Post(input,true);
    private async Task<IActionResult> Post(StockPostInput input,bool issue)
    {
        if(input.OperationKey==Guid.Empty)ModelState.AddModelError("",StockPresentation.Error("InvalidOperationKey"));
        if(input.ItemId==Guid.Empty || input.LocationId==Guid.Empty)ModelState.AddModelError("",StockPresentation.Error("InvalidStockTarget"));
        if(issue && string.IsNullOrWhiteSpace(input.Reason))ModelState.AddModelError(nameof(input.Reason),"Enter a reason for this issue.");
        if(!issue && string.IsNullOrWhiteSpace(input.Reference))ModelState.AddModelError(nameof(input.Reference),"Enter the receipt's business reference.");
        if(!issue && input.BusinessDate is null)ModelState.AddModelError(nameof(input.BusinessDate),"Choose the receipt's business date.");
        if(ModelState.IsValid)try
        {
            var result=issue?await stock.IssueAsync(new(input.ItemId,input.LocationId,input.Quantity!.Value,
                input.RecipientEmployeeId,input.RecipientDepartmentId,input.Reason,input.OperationKey))
                :await stock.ReceiveAsync(new(input.ItemId,input.LocationId,input.Quantity!.Value,input.Reference,input.BusinessDate!.Value,input.OperationKey));
            TempData["StockPosted"]=issue?"Stock issue confirmed.":"Stock receipt confirmed.";
            return RedirectToAction(nameof(Movement),new{id=result.MovementId});
        }
        catch(RuleException error) when(TransactionRecovery.CanHandle(error))
        {
            TransactionRecovery.ApplyRule(this, TransactionArea.Stock, error, StockPresentation.Error, StockPresentation.ErrorField(error.Code));
            if(TransactionRecovery.IsUnconfirmed(error)){ViewData["Issue"]=issue;return View("Retry",input);}
        }
        catch(Exception error) when(TransactionRecovery.IsTransportFailure(error))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            ViewData["Issue"]=issue;
            return View("Retry",input);
        }
        TransactionRecovery.EnsureInvalid(this);
        return await Form(input,issue);
    }
    private async Task<IActionResult> Form(StockPostInput input,bool issue)
    {
        var lookups=await stock.LookupsAsync(true);StockTarget? target=null;
        if(input.ItemId!=Guid.Empty && input.LocationId!=Guid.Empty)
        {
            try{target=await stock.TargetAsync(input.ItemId,input.LocationId);}
            catch(RuleException error) when(error.Code=="InvalidStockTarget")
            {
                ModelState.AddModelError("",StockPresentation.Error(error.Code));
                if(Response.StatusCode<400)Response.StatusCode=400;
            }
        }
        if(HttpMethods.IsPost(Request.Method) && target is null)
        {ViewData["Issue"]=issue;ViewData["Rejected"]=true;return View("Retry",input);}
        return View("Post",new StockFormPage(input,lookups,target,issue));
    }
}
public sealed class StockPostInput
{
    public Guid ItemId {get;set;}
    public Guid LocationId {get;set;}
    public Guid OperationKey {get;set;}
    [Required,Range(typeof(decimal),"0.001","999999999999999.999")] public decimal? Quantity {get;set;}
    [MaxLength(100)] public string Reference {get;set;}="";
    public DateOnly? BusinessDate {get;set;}
    [MaxLength(500)] public string Reason {get;set;}="";
    public Guid? RecipientEmployeeId {get;set;}
    public Guid? RecipientDepartmentId {get;set;}
}

