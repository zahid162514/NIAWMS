using NIAWMS.Application.Custody;
using NIAWMS.Web.Components.Recovery;
using NIAWMS.Web.Features.Custody;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Catalog;

using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Controllers;
[Route("custody")]
public sealed class CustodyController(ICustodyService equipment,ICatalogService catalog):Controller
{
    private bool Operator=>User.IsInRole("WarehouseManager")||User.IsInRole("WarehouseOperator");
    [HttpGet("")]public async Task<IActionResult> Index(int page=1,bool includeReturned=false,bool overdueOnly=false)
    {var search=new CustodySearch(page,includeReturned,overdueOnly);return View(new CustodiesPage(await equipment.ListAsync(search),search,Operator));}
    [HttpGet("approved")]public async Task<IActionResult> Approved(int page=1,Guid? assetId=null)=>View(new ApprovedIssuesPage(await equipment.ApprovedAsync(page,assetId),assetId));
    [HttpGet("find")]public async Task<IActionResult> Find(){await equipment.ListAsync(new());return View(new CustodyLookupInput());}
    [HttpGet("lookup")]public async Task<IActionResult> Lookup(CustodyLookupInput input)
    {
        if(ModelState.IsValid)try
        {
            var found=await equipment.LookupAsync(input.Tag);
            return found.CustodyId is {} id?RedirectToAction(nameof(Details),new{id}):RedirectToAction(nameof(Approved),new{assetId=found.AssetId});
        }
        catch(RuleException e)when(e.Code is "NotFound" or "InvalidCode"){ModelState.AddModelError(nameof(input.Tag),"No open custody is available to you for this tag. Check the tag or use your custody list.");Response.StatusCode=404;}
        if(Response.StatusCode<400)Response.StatusCode=400;return View("Find",input);
    }
    [HttpGet("{id:guid}")]public async Task<IActionResult> Details(Guid id)
    {
        var data=await equipment.DetailsAsync(id);
        if(TempData.Peek("CustodyReceipt") is string receipt && receipt.StartsWith(id.ToString("D")+"|",StringComparison.Ordinal))
            ViewData["CustodyReceipt"]=((string?)TempData["CustodyReceipt"])?.Split('|').Last();
        return View(data);
    }
    [HttpGet("checkout/{id:guid}")]public async Task<IActionResult> Checkout(Guid id,string? tag)
    {
        var data=await equipment.PrepareAsync(id);var input=new CheckoutInput{RequestVersion=Convert.ToBase64String(data.Request.RowVersion),AssetVersion=Convert.ToBase64String(data.Asset.RowVersion),OperationKey=Guid.NewGuid()};
        input.ScannedAssetId=await Resolve(tag,data.Asset.Id);
        return View(new CheckoutPage(data,input,tag is {Length:>64}?tag[..64]:tag));
    }
    private async Task<Guid> Resolve(string? tag,Guid expected)
    {
        if(string.IsNullOrWhiteSpace(tag))return Guid.Empty;
        try
        {
            var id=await catalog.ResolveTagAsync(tag);if(id!=expected)throw new RuleException("WrongScannedAsset");return id;
        }
        catch(RuleException e)when(e.Code is "NotFound" or "InvalidCode" or "WrongScannedAsset")
        {ModelState.AddModelError("tag",e.Code=="WrongScannedAsset"?CustodyPresentation.Error(e.Code):"No matching asset tag. Check the printed tag and try again.");Response.StatusCode=e.Code=="NotFound"?404:400;return Guid.Empty;}
    }
    [HttpPost("checkout/{id:guid}")]public async Task<IActionResult> Checkout(Guid id,CheckoutInput input)
    {
        if(ModelState.IsValid)try
        {
            var result=await equipment.CheckoutAsync(new(id,input.ScannedAssetId,input.ConditionOut!.Value,VersionToken.Parse(input.RequestVersion),VersionToken.Parse(input.AssetVersion),input.OperationKey));
            TempData["CustodyReceipt"]=$"{result.Id:D}|issued";
            return RedirectToAction(nameof(Details),new{id=result.Id});
        }
        catch(RuleException e) when(TransactionRecovery.CanHandle(e))
        {
            TransactionRecovery.ApplyRule(this, TransactionArea.Custody, e, CustodyPresentation.Error);
            if(TransactionRecovery.IsUnconfirmed(e))return View("Retry",new CustodyRetry("Checkout",id,input,null));
        }
        catch(Exception e) when(TransactionRecovery.IsTransportFailure(e))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return View("Retry",new CustodyRetry("Checkout",id,input,null));
        }
        TransactionRecovery.EnsureInvalid(this);
        return View(new CheckoutPage(await equipment.PrepareAsync(id),input,null));
    }
    [HttpGet("{id:guid}/return")]public async Task<IActionResult> Return(Guid id,string? tag)
    {
        var locations=await equipment.LocationsAsync();var data=await equipment.DetailsAsync(id);
        if(data.Custody.ClosedAtUtc is not null)return RedirectToAction(nameof(Details),new{id});
        var input=new ReturnInput{OperationKey=Guid.NewGuid(),AssetVersion=Convert.ToBase64String(data.AssetVersion),RequestVersion=Convert.ToBase64String(data.RequestVersion),CustodyVersion=Convert.ToBase64String(data.Custody.RowVersion)};
        input.ScannedAssetId=await Resolve(tag,data.Custody.AssetId);return View(new ReturnPage(data,input,locations,tag is {Length:>64}?tag[..64]:tag));
    }
    [HttpPost("{id:guid}/return")]public async Task<IActionResult> Return(Guid id,ReturnInput input)
    {
        if(ModelState.IsValid)try
        {
            var result=await equipment.ReturnAsync(new(id,input.ScannedAssetId,input.ReceivingLocationId,input.ConditionIn!.Value,input.MissingComponents??"",input.Inspection!.Value,input.InspectionNotes,input.PhysicalReceived,
                VersionToken.Parse(input.CustodyVersion),VersionToken.Parse(input.AssetVersion),VersionToken.Parse(input.RequestVersion),input.OperationKey));
            TempData["CustodyReceipt"]=$"{result.Id:D}|returned";
            return RedirectToAction(nameof(Details),new{id=result.Id});
        }
        catch(RuleException e) when(TransactionRecovery.CanHandle(e))
        {
            TransactionRecovery.ApplyRule(this, TransactionArea.Custody, e, CustodyPresentation.Error);
            if(TransactionRecovery.IsUnconfirmed(e))return View("Retry",new CustodyRetry("Return",id,null,input));
            var field=e.Code switch {"PhysicalReceiptRequired"=>nameof(input.PhysicalReceived),"MissingComponentsRequired"=>nameof(input.MissingComponents),"InspectionMismatch"=>nameof(input.Inspection),"ActiveLocationRequired"=>nameof(input.ReceivingLocationId),_=>null};
            if(field is not null)ModelState.AddModelError(field,CustodyPresentation.Error(e.Code));
        }
        catch(Exception e) when(TransactionRecovery.IsTransportFailure(e))
        {
            TransactionRecovery.MarkUnconfirmed(this);
            return View("Retry",new CustodyRetry("Return",id,null,input));
        }
        TransactionRecovery.EnsureInvalid(this);
        return View(new ReturnPage(await equipment.DetailsAsync(id),input,await equipment.LocationsAsync(),null));
    }
}
public sealed class CustodyLookupInput{[Required,MaxLength(64)]public string Tag {get;set;}="";}
public sealed class CheckoutInput
{
    public Guid ScannedAssetId {get;set;}
    [Required]public AssetCondition? ConditionOut {get;set;}
    [Required,MaxLength(40)]public string RequestVersion {get;set;}="";
    [Required,MaxLength(40)]public string AssetVersion {get;set;}="";
    public Guid OperationKey {get;set;}
}
public sealed class ReturnInput
{
    public Guid ScannedAssetId {get;set;}
    public Guid ReceivingLocationId {get;set;}
    [Required]public AssetCondition? ConditionIn {get;set;}
    [Required]public InspectionOutcome? Inspection {get;set;}
    [MaxLength(500)]public string? MissingComponents {get;set;}="";
    [Required,MaxLength(500)]public string InspectionNotes {get;set;}="";
    public bool PhysicalReceived {get;set;}
    [Required,MaxLength(40)]public string CustodyVersion {get;set;}="";
    [Required,MaxLength(40)]public string AssetVersion {get;set;}="";
    [Required,MaxLength(40)]public string RequestVersion {get;set;}="";
    public Guid OperationKey {get;set;}
}
