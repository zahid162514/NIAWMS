using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Identity;

namespace NIAWMS.Web.Controllers;

public sealed class HomeController(IAccountService accounts) : Controller
{
    public async Task<IActionResult> Index() => View(await accounts.StateAsync());
    [AllowAnonymous,IgnoreAntiforgeryToken] public IActionResult Error() { Response.StatusCode=500; return View(); }
}
