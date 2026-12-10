using NIAWMS.Application.Organization;
using NIAWMS.Web.Features.Administration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Identity;
using NIAWMS.Web.Controllers;


namespace NIAWMS.PreviewHost;

// Read-only Razor samples, with no credential adapter, admin identity or mutation routes.
[AllowAnonymous, Route("preview/screens")]
public sealed class PresentationSamplesController : Controller
{
    [HttpGet("{screen}")]
    public IActionResult Screen(string screen)
    {
        var department=new DepartmentSummary(Guid.Parse("10000000-0000-0000-0000-000000000001"),"PRODUCTION","Production",true);
        var employee=new EmployeeSummary(Guid.Parse("20000000-0000-0000-0000-000000000001"),"DEMO-01","Demo equipment coordinator",department.Id,null,true);
        var organization=new OrganizationSnapshot([department],[employee]);
        var account=new AccountSummary(Guid.Parse("30000000-0000-0000-0000-000000000001"),"demo.coordinator",true,true,false,["WarehouseOperator"]);
        object model; string controller,action;
        switch(screen)
        {
            case "login": controller="Account";action="Login";model=new LoginInput{ReturnUrl="/"};break;
            case "mfa": controller="Account";action="Mfa";model=new MfaInput{ReturnUrl="/"};break;
            case "password": controller="Account";action="ChangePassword";model=new PasswordInput();break;
            case "reset": controller="Account";action="ResetPassword";model=new ResetInput();break;
            case "accounts": controller="Admin";action="Accounts";model=new AccountsPage([account],organization);break;
            case "organization": controller="Admin";action="Organization";model=new OrganizationPage(organization);break;
            case "audit": controller="Admin";action="Audit";model=new AuditPage([new(new DateTimeOffset(2026,11,15,6,0,0,TimeSpan.Zero),account.Id,"AccountCreated","Account",account.Id,"Synthetic presentation record")],1);break;
            default: return NotFound();
        }
        HttpContext.Items["PresentationSample"]=true;
        RouteData.Values["controller"]=controller;RouteData.Values["action"]=action;
        return View("~/Views/"+controller+"/"+action+".cshtml",model);
    }
}
