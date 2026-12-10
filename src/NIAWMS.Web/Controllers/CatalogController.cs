using NIAWMS.Web.Features.Catalog;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Catalog;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;


namespace NIAWMS.Web.Controllers;
[Route("catalog")]
public sealed class CatalogController(ICatalogService catalog) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(string? term,bool includeInactive=false,int page=1,TrackingType? trackingType=null)
    {
        ViewBag.Lookups=await catalog.LookupsAsync(); ViewBag.Search=new ItemSearch(term,includeInactive,page,trackingType);
        var data=await catalog.ItemsAsync(new(term,includeInactive,page,trackingType));
        ViewBag.ReturnUrl=Url.Action(nameof(Index),new{term,includeInactive,page=data.Number,trackingType})!;
        return View(data);
    }
    [HttpGet("new")] public async Task<IActionResult> Create(string? returnUrl=null)
    {
        var lookups=await catalog.LookupsAsync(); if(!lookups.CanManage) return Forbid(); ViewBag.Lookups=lookups;
        return View("Edit",new ItemInput{ReturnUrl=CatalogPresentation.ListReturn(returnUrl)});
    }
    [HttpGet("{id:guid}/edit")] public async Task<IActionResult> Edit(Guid id,string? returnUrl=null)
    {
        var lookups=await catalog.LookupsAsync(); if(!lookups.CanManage) return Forbid(); ViewBag.Lookups=lookups;
        var item=await catalog.ItemAsync(id);
        ViewBag.CurrentItem=item;
        return View(new ItemInput{Id=id,Code=item.Code,Name=item.Name,CategoryId=item.CategoryId,TrackingType=item.TrackingType,UnitCode=item.UnitCode,IsActive=item.IsActive,Version=item.Version,ReturnUrl=CatalogPresentation.ListReturn(returnUrl)});
    }
    [HttpPost("save")] public async Task<IActionResult> Save(ItemInput input)
    {
        var lookups=await catalog.LookupsAsync();
        if(!lookups.CanManage) throw new RuleException("Forbidden");
        ViewBag.Lookups=lookups;
        input.ReturnUrl=CatalogPresentation.ListReturn(input.ReturnUrl);
        if(input.Id is {} id)
        {
            var current=await catalog.ItemAsync(id); ViewBag.CurrentItem=current;
            // Identity is display-only in this editor; never take its code from the submitted form.
            input.Code=current.Code; ModelState.Remove(nameof(input.Code));
        }
        if(input.CategoryId==Guid.Empty) ModelState.AddModelError(nameof(input.CategoryId),"Select an active category.");
        if(!ModelState.IsValid) return View("Edit",input);
        try
        {
            await catalog.SaveItemAsync(new(input.Id,input.Code,input.Name,input.CategoryId,input.TrackingType,input.UnitCode,input.IsActive,input.Id is null?[]:VersionToken.Parse(input.Version)));
            TempData["CatalogSaved"]=input.Id is null?$"{input.Code} added to the catalog.":$"{input.Code} updated.";
            return LocalRedirect(input.ReturnUrl!);
        }
        catch(RuleException error) when(error.Code is not ("Forbidden" or "NotFound"))
        {
            if((error.Code is "TrackingModelIsLocked" or "Conflict") && input.Id is {} lockedId)
                ViewBag.CurrentItem=await catalog.ItemAsync(lockedId); // Refresh the comparison/lock fact, never the submitted version/draft.
            ModelState.AddModelError(CatalogPresentation.ErrorField(error.Code),CatalogPresentation.Error(error.Code));
            ViewData["Conflict"]=error.Code=="Conflict";
            Response.StatusCode=error.Code is "Conflict" or "DuplicateCode"?409:400;
            return View("Edit",input);
        }
    }
}
public sealed class ItemInput
{
    [MaxLength(2048)] public string? ReturnUrl {get;set;}
    public Guid? Id {get;set;}
    [Required,MaxLength(64)] public string Code {get;set;}="";
    [Required,MaxLength(160)] public string Name {get;set;}="";
    public Guid CategoryId {get;set;}
    [EnumDataType(typeof(TrackingType))] public TrackingType TrackingType {get;set;}=TrackingType.Serialized;
    [Required,MaxLength(8)] public string UnitCode {get;set;}="EA";
    public bool IsActive {get;set;}=true;
    [MaxLength(40)] public string? Version {get;set;}
}
