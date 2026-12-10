using NIAWMS.Web.Features.Catalog;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Catalog;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Controllers;
[Route("locations")]
public sealed class LocationsController(ICatalogService catalog) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index() => View(new SetupPage(await catalog.LookupsAsync()));
    [HttpPost("save")] public async Task<IActionResult> Save(MasterInput input)
    {
        var lookups=await catalog.LookupsAsync();
        if(!lookups.CanManage) throw new RuleException("Forbidden");
        if(!Enum.IsDefined(input.Kind)) throw new RuleException("InvalidMasterType");
        if(input.Id is {} id)
        {
            if(input.Kind==MasterKind.Location)
            {
                var current=lookups.Locations.FirstOrDefault(x=>x.Id==id) ?? throw new RuleException("NotFound");
                input.Code=current.Code; input.WarehouseId=current.WarehouseId;
                ModelState.Remove(nameof(input.WarehouseId));
            }
            else
            {
                var current=(input.Kind==MasterKind.Category?lookups.Categories:lookups.Warehouses).FirstOrDefault(x=>x.Id==id) ?? throw new RuleException("NotFound");
                input.Code=current.Code;
            }
            ModelState.Remove(nameof(input.Code));
        }
        if(input.Kind==MasterKind.Location && (input.WarehouseId is null || input.WarehouseId==Guid.Empty))
            ModelState.AddModelError(nameof(input.WarehouseId),"Select an active warehouse.");
        if(!ModelState.IsValid) { Response.StatusCode=400; return View("Index",new SetupPage(lookups,input)); }
        try
        {
            await catalog.SaveMasterAsync(new(input.Kind,input.Id,input.Code,input.Name,input.IsActive,input.WarehouseId,input.Id is null?[]:VersionToken.Parse(input.Version)));
            TempData["SetupSaved"]=$"{char.ToUpperInvariant(CatalogPresentation.Kind(input.Kind)[0])}{CatalogPresentation.Kind(input.Kind)[1..]} saved.";
            return Redirect(Url.Action(nameof(Index))+"#"+CatalogPresentation.Section(input.Kind));
        }
        catch(RuleException error) when(error.Code is not ("Forbidden" or "NotFound"))
        {
            ModelState.AddModelError(CatalogPresentation.ErrorField(error.Code),CatalogPresentation.Error(error.Code));
            Response.StatusCode=error.Code is "Conflict" or "DuplicateCode"?409:400;
            if(error.Code=="Conflict") lookups=await catalog.LookupsAsync();
            return View("Index",new SetupPage(lookups,input,error.Code=="Conflict"));
        }
    }
}
public sealed class MasterInput
{
    public MasterKind Kind {get;set;}
    public Guid? Id {get;set;}
    [Required,MaxLength(64)] public string Code {get;set;}="";
    [Required,MaxLength(160)] public string Name {get;set;}="";
    public bool IsActive {get;set;}=true;
    public Guid? WarehouseId {get;set;}
    [MaxLength(40)] public string? Version {get;set;}
}
