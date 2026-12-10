using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace NIAWMS.PreviewHost;

[Route("preview")]
public sealed class PreviewController:Controller
{
    public static readonly string[] AllowedRoles=["WarehouseOperator","WarehouseManager","Employee","Auditor","DepartmentManager"];
    [AllowAnonymous,HttpGet("")] public IActionResult Index()=>View();
    [AllowAnonymous,HttpPost("role")] public async Task<IActionResult> Role(string role)
    {
        if(!AllowedRoles.Contains(role)) return BadRequest("Select a synthetic role.");
        var actor=NIAWMS.TestSupport.FixedActor.ForRole(role);
        var claims=new[]{new Claim(ClaimTypes.NameIdentifier,actor.UserId.ToString()),new Claim(ClaimTypes.Name,"Synthetic "+role),new Claim(ClaimTypes.Role,role)};
        await HttpContext.SignInAsync("Preview",new ClaimsPrincipal(new ClaimsIdentity(claims,"Preview")));
        return Redirect("/assets");
    }
    [AllowAnonymous,HttpGet("denied")] public IActionResult Denied(){Response.StatusCode=403;return Content("This synthetic role cannot perform that operation.");}
}
