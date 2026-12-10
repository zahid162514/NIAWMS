using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Security;

public sealed class SessionRequirementsFilter(IAccountService accounts, ILogger<SessionRequirementsFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated == true
            && context.RouteData.Values["controller"]?.ToString() is not ("Account" or "Home"))
        {
            var state=await accounts.StateAsync();
            if (state.MustChangePassword) { context.Result=new RedirectToActionResult("ChangePassword","Account",null); return; }
            if (state.NeedsMfaEnrollment) { context.Result=new RedirectToActionResult("SetupMfa","Account",null); return; }
            if (state.NeedsMfaChallenge) { context.Result=new RedirectToActionResult("Reauthenticate","Account",null); return; }
        }
        var executed=await next();
        if (executed.Exception is RuleException rule)
        {
            logger.LogWarning("Rejected application action {Code}; correlation {Correlation}",rule.Code,context.HttpContext.TraceIdentifier);
            executed.ExceptionHandled=true;
            executed.Result=new ViewResult { ViewName="~/Views/Shared/RuleError.cshtml", ViewData=new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary(new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(),context.ModelState) { Model=rule.Code } };
            context.HttpContext.Response.StatusCode=rule.Code=="Forbidden" ? 403 : rule.Code=="NotFound" ? 404
                : rule.Code is "Conflict" or "DuplicateTag" or "DuplicateCode" or "InvalidRequestState" or "AssetAlreadyIssued" or "CustodyAlreadyReturned" ? 409 : 400;
        }
    }
}
