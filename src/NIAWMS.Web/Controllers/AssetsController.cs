using NIAWMS.Web.Features.Assets;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Catalog;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;


namespace NIAWMS.Web.Controllers;

[Route("assets")]
public sealed class AssetsController(ICatalogService catalog,IAssetLabelEncoder encoder,AssetLinkOptions links) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(string? term,bool includeArchived=false,int page=1,Guid? itemId=null)
    {
        ViewBag.Lookups=await catalog.LookupsAsync(); ViewBag.Search=new AssetSearch(term,includeArchived,page,itemId);
        var data=await catalog.AssetsAsync(new(term,includeArchived,page,itemId));
        ViewBag.ReturnUrl=Url.Action(nameof(Index),new{term,includeArchived,page=data.Number,itemId})!;
        return View(data);
    }
    [HttpGet("find")] public async Task<IActionResult> Find()
    { _=await catalog.LookupsAsync(); return View(new AssetLookupInput()); }
    [HttpGet("lookup")] public async Task<IActionResult> Lookup([Required,MaxLength(64)] string tag)
    {
        if(!ModelState.IsValid) { Response.StatusCode=400; return View("Find",new AssetLookupInput{Tag=tag??""}); }
        try { return RedirectToAction(nameof(Detail),new{id=await catalog.ResolveTagAsync(tag)}); }
        catch(RuleException error) when(error.Code is "NotFound" or "InvalidCode")
        {
            ModelState.AddModelError("tag",error.Code=="NotFound"?"No asset matches this tag. Check the tag and try again.":"Enter a valid asset tag.");
            Response.StatusCode=error.Code=="NotFound"?404:400; return View("Find",new AssetLookupInput{Tag=tag});
        }
    }
    [HttpGet("scan-tag")]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> ScanTag(string? payload)
    {
        if(payload is null || payload.Length>512 || !Uri.TryCreate(payload,UriKind.Absolute,out var uri)
            || !Guid.TryParse(uri.Segments.LastOrDefault(),out var id)
            || !string.Equals(payload,links.ForAsset(id),StringComparison.Ordinal)) return BadRequest();
        var asset=await catalog.AssetAsync(id);
        return Json(new { tag=asset.Summary.Tag });
    }
    [HttpGet("{id:guid}")] public async Task<IActionResult> Detail(Guid id,string? returnUrl=null)
    { ViewBag.ReturnUrl=AssetPresentation.ListReturn(returnUrl); return View(await catalog.AssetAsync(id)); }
    [HttpGet("new")] public async Task<IActionResult> Create(string? returnUrl=null,Guid? itemId=null,Guid? locationId=null)
    {
        var lookups=await catalog.LookupsAsync(); if(!lookups.CanManage) return Forbid();
        ViewBag.Lookups=lookups;
        return View(new AssetInput{ReturnUrl=AssetPresentation.ListReturn(returnUrl),
            ItemId=lookups.Items.Any(x=>x.Id==itemId && x.IsActive && x.TrackingType==TrackingType.Serialized)?itemId!.Value:Guid.Empty,
            LocationId=lookups.Locations.Any(x=>x.Id==locationId && x.IsActive)?locationId!.Value:Guid.Empty});
    }
    [HttpPost("new")] public async Task<IActionResult> Create(AssetInput input)
    {
        var lookups=await catalog.LookupsAsync(); if(!lookups.CanManage) throw new RuleException("Forbidden");
        ViewBag.Lookups=lookups; input.ReturnUrl=AssetPresentation.ListReturn(input.ReturnUrl);
        if(input.ItemId==Guid.Empty) ModelState.AddModelError(nameof(input.ItemId),"Select a serialized catalog item.");
        if(input.LocationId==Guid.Empty) ModelState.AddModelError(nameof(input.LocationId),"Select a storage location.");
        if(!ModelState.IsValid) return View(input);
        try
        {
            var id=await catalog.RegisterAssetAsync(new(input.ItemId,input.Tag,input.SerialNumber,input.Make,input.Model,input.LocationId,input.Condition));
            TempData["AssetReceipt"]=$"{id:D}|registered|{input.ItemId:D}|{input.LocationId:D}";
            return RedirectToAction(nameof(Detail),new{id,returnUrl=input.ReturnUrl});
        }
        catch(RuleException error) when(error.Code is not ("Forbidden" or "NotFound"))
        {
            var field=error.Code=="DuplicateTag"?nameof(input.Tag):error.Code=="ActiveItemRequired"?nameof(input.ItemId):error.Code=="ActiveLocationRequired"?nameof(input.LocationId):"";
            ModelState.AddModelError(field,AssetPresentation.Error(error.Code));
            Response.StatusCode=error.Code is "DuplicateTag" or "Conflict"?409:400; return View(input);
        }
    }
    [HttpGet("{id:guid}/edit")] public async Task<IActionResult> Edit(Guid id,string? returnUrl=null)
    {
        var asset=await catalog.AssetAsync(id); if(!asset.CanManage || !asset.Summary.IsActive) return Forbid();
        return View(new EditAssetInput{Id=id,Tag=asset.Summary.Tag,SerialNumber=asset.SerialNumber,Make=asset.Summary.Make,Model=asset.Summary.Model,Version=asset.Version!,ReturnUrl=AssetPresentation.ListReturn(returnUrl)});
    }
    [HttpPost("{id:guid}/edit")] public async Task<IActionResult> Edit(Guid id,EditAssetInput input)
    {
        if(id!=input.Id) return BadRequest();
        var asset=await catalog.AssetAsync(id); if(!asset.CanManage || !asset.Summary.IsActive) return Forbid();
        input.Tag=asset.Summary.Tag; ModelState.Remove(nameof(input.Tag));
        input.ReturnUrl=AssetPresentation.ListReturn(input.ReturnUrl);
        if(!ModelState.IsValid) return View(input);
        try
        {
            await catalog.EditAssetAsync(new(id,input.SerialNumber,input.Make,input.Model,VersionToken.Parse(input.Version)));
            TempData["AssetReceipt"]=$"{id:D}|edited";
            return RedirectToAction(nameof(Detail),new{id,returnUrl=input.ReturnUrl});
        }
        catch(RuleException error) when(error.Code is not ("Forbidden" or "NotFound"))
        {
            ViewData["Conflict"]=error.Code=="Conflict";
            if(error.Code=="Conflict") ViewData["CurrentAsset"]=await catalog.AssetAsync(id);
            ModelState.AddModelError("",AssetPresentation.Error(error.Code));
            Response.StatusCode=error.Code=="Conflict"?409:400; return View(input);
        }
    }
    [HttpPost("{id:guid}/archive")] public async Task<IActionResult> Archive(Guid id,[Required,MaxLength(40)] string version,[Required,MaxLength(500)] string reason,string? returnUrl=null)
    {
        var asset=await catalog.AssetAsync(id);
        if(!asset.CanManage) return Forbid();
        returnUrl=AssetPresentation.ListReturn(returnUrl);
        if(!ModelState.IsValid) return ArchiveError(asset,returnUrl,reason,"A current version and archive reason are required.",400);
        try
        {
            await catalog.DeactivateAssetAsync(id,VersionToken.Parse(version),reason);
            TempData["AssetReceipt"]=$"{id:D}|archived";
            return RedirectToAction(nameof(Detail),new{id,returnUrl});
        }
        catch(RuleException error) when(error.Code is not ("Forbidden" or "NotFound"))
        {
            return ArchiveError(await catalog.AssetAsync(id),returnUrl,reason,AssetPresentation.Error(error.Code),error.Code=="Conflict"?409:400);
        }
    }
    private IActionResult ArchiveError(AssetDetails asset,string returnUrl,string? reason,string message,int status)
    {
        ViewBag.ReturnUrl=returnUrl; ViewData["ArchiveError"]=message; ViewData["ArchiveReason"]=reason;
        Response.StatusCode=status; return View("Detail",asset);
    }
    [HttpGet("{id:guid}/label")] public async Task<IActionResult> Label(Guid id,string? returnUrl=null)
    {
        var asset=await catalog.AssetAsync(id); ViewBag.AssetUrl=links.ForAsset(id); ViewBag.ReturnUrl=AssetPresentation.ListReturn(returnUrl); return View(asset.Summary);
    }
    [HttpGet("{id:guid}/qr.png")] public async Task<IActionResult> Qr(Guid id)
    {
        _=await catalog.AssetAsync(id); return File(encoder.EncodePng(links.ForAsset(id)),"image/png");
    }
}
public sealed class AssetInput
{
    [MaxLength(2048)] public string? ReturnUrl {get;set;}
    public Guid ItemId {get;set;}
    [Required,MaxLength(64)] public string Tag {get;set;}="";
    [MaxLength(160)] public string? SerialNumber {get;set;}
    [Required,MaxLength(160)] public string Make {get;set;}="";
    [Required,MaxLength(160)] public string Model {get;set;}="";
    public Guid LocationId {get;set;}
    public AssetCondition Condition {get;set;}=AssetCondition.Good;
}
public sealed class EditAssetInput
{
    [MaxLength(2048)] public string? ReturnUrl {get;set;}
    public Guid Id {get;set;}
    public string Tag {get;set;}="";
    [MaxLength(160)] public string? SerialNumber {get;set;}
    [Required,MaxLength(160)] public string Make {get;set;}="";
    [Required,MaxLength(160)] public string Model {get;set;}="";
    [Required,MaxLength(40)] public string Version {get;set;}="";
}
public sealed class AssetLookupInput { public string Tag {get;set;}=""; }
public static class VersionToken
{
    public static byte[] Parse(string? input)
    {
        try { var bytes=Convert.FromBase64String(input??""); if(bytes.Length==8) return bytes; }
        catch(FormatException) { }
        throw new RuleException("Conflict");
    }
}
