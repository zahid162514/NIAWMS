using NIAWMS.Web.Features.Administration;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;


namespace NIAWMS.Web.Controllers;

[EnableRateLimiting("login")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AccountController(IAccountService accounts) : Controller
{
    [AllowAnonymous, HttpGet] public IActionResult Login(string? returnUrl=null)
    {
        ModelState.Remove(nameof(LoginInput.ReturnUrl));
        return View(new LoginInput { ReturnUrl=SafeUrl(returnUrl) });
    }
    [AllowAnonymous, HttpPost] public async Task<IActionResult> Login(LoginInput input)
    {
        input.ReturnUrl=SafeUrl(input.ReturnUrl); ModelState.Remove(nameof(LoginInput.ReturnUrl));
        if (!ModelState.IsValid) { ClearSecrets(input); return View(input); }
        var result=await accounts.LoginAsync(input.UserName,input.Password);
        if (result.RequiresTwoFactor) return RedirectToAction(nameof(Mfa),new { returnUrl=SafeUrl(input.ReturnUrl) });
        if (result.Succeeded) return LocalRedirect(SafeUrl(input.ReturnUrl));
        ModelState.AddModelError("","Sign-in failed. Check your credentials or try again later."); ClearSecrets(input); return View(input);
    }
    [AllowAnonymous,HttpGet] public IActionResult Mfa(string? returnUrl=null)
    {
        ModelState.Remove(nameof(MfaInput.ReturnUrl));
        return View(new MfaInput { ReturnUrl=SafeUrl(returnUrl) });
    }
    [AllowAnonymous,HttpPost] public async Task<IActionResult> Mfa(MfaInput input)
    {
        input.ReturnUrl=SafeUrl(input.ReturnUrl); ModelState.Remove(nameof(input.ReturnUrl));
        ViewData["RecoveryMode"] = !string.IsNullOrWhiteSpace(input.RecoveryCode);
        if (ModelState.IsValid && await accounts.VerifyMfaAsync(input.Code ?? "",input.RecoveryCode)) return LocalRedirect(SafeUrl(input.ReturnUrl));
        ModelState.AddModelError("","Verification failed. Enter a current authenticator code or an unused recovery code."); ClearSecrets(input); return View(input);
    }
    [HttpPost] public async Task<IActionResult> Logout() { await accounts.LogoutAsync(); return RedirectToAction(nameof(Login)); }
    [HttpPost,ActionName("Reauthenticate")] public async Task<IActionResult> ReauthenticatePost() { await accounts.LogoutAsync(); return RedirectToAction(nameof(Login)); }
    [HttpGet] public IActionResult Reauthenticate() => View();
    [HttpGet] public IActionResult ChangePassword() => View(new PasswordInput());
    [HttpPost] public async Task<IActionResult> ChangePassword(PasswordInput input)
    {
        if (ModelState.IsValid) try
        {
            await accounts.ChangePasswordAsync(input.CurrentPassword,input.NewPassword);
            TempData["AuthNotice"] = "Password changed. Sign in with your new password."; return RedirectToAction(nameof(Login));
        }
        catch (RuleException error) when (error.Code is not ("Forbidden" or "NotFound")) { ModelState.AddModelError("",IdentityPresentation.Error(error.Code)); }
        ClearSecrets(input); return View(input);
    }
    [AllowAnonymous,HttpGet] public IActionResult ResetPassword() => View(new ResetInput());
    [AllowAnonymous,HttpPost] public async Task<IActionResult> ResetPassword(ResetInput input)
    {
        if (ModelState.IsValid) try
        {
            await accounts.ResetPasswordAsync(input.UserName,input.Token,input.NewPassword);
            TempData["AuthNotice"] = "Password reset. Sign in with your new password."; return RedirectToAction(nameof(Login));
        }
        catch (RuleException error) when (error.Code is not ("Forbidden" or "NotFound")) { ModelState.AddModelError("",IdentityPresentation.Error("InvalidReset")); }
        ClearSecrets(input); return View(input);
    }
    [HttpGet] public IActionResult SetupMfa() => View("BeginMfa");
    [HttpPost] public async Task<IActionResult> BeginMfa() => View("SetupMfa",await accounts.BeginMfaAsync());
    [HttpPost] public async Task<IActionResult> SetupMfa([Required,MaxLength(20)] string code)
    {
        if (!ModelState.IsValid) return View(await accounts.BeginMfaAsync());
        try { return View("RecoveryCodes",await accounts.ConfirmMfaAsync(code)); }
        catch (RuleException error) when (error.Code=="InvalidMfaCode")
        {
            ModelState.SetModelValue(nameof(code),(string?)null,null);
            ModelState.AddModelError(nameof(code),IdentityPresentation.Error(error.Code));
            return View(await accounts.BeginMfaAsync());
        }
    }
    [AllowAnonymous,HttpGet] public IActionResult Denied() { Response.StatusCode=403; return View(); }
    private string SafeUrl(string? value) => Url.IsLocalUrl(value) ? value! : "/";
    private void ClearSecrets(object input)
    {
        string[] fields=input switch
        {
            LoginInput x => Clear(()=>x.Password="",nameof(x.Password)),
            MfaInput x => Clear(()=>{x.Code="";x.RecoveryCode=null;},nameof(x.Code),nameof(x.RecoveryCode)),
            PasswordInput x => Clear(()=>{x.CurrentPassword="";x.NewPassword="";},nameof(x.CurrentPassword),nameof(x.NewPassword)),
            ResetInput x => Clear(()=>{x.Token="";x.NewPassword="";},nameof(x.Token),nameof(x.NewPassword)), _ => []
        };
        foreach(var field in fields) ModelState.SetModelValue(field,(string?)null,null);
    }
    private static string[] Clear(Action clear,params string[] fields) { clear(); return fields; }
}

public sealed class LoginInput
{
    [Required,MaxLength(160)] public string UserName { get; set; }="";
    [Required,MaxLength(256),DataType(DataType.Password)] public string Password { get; set; }="";
    public string? ReturnUrl { get; set; }
}
public sealed class MfaInput
{
    [MaxLength(20)] public string? Code { get; set; }
    [MaxLength(100)] public string? RecoveryCode { get; set; }
    public string? ReturnUrl { get; set; }
}
public sealed class PasswordInput
{
    [Required,MaxLength(256),DataType(DataType.Password)] public string CurrentPassword { get; set; }="";
    [Required,MinLength(14),MaxLength(256),DataType(DataType.Password)] public string NewPassword { get; set; }="";
}
public sealed class ResetInput
{
    [Required,MaxLength(160)] public string UserName { get; set; }="";
    [Required,MaxLength(4096)] public string Token { get; set; }="";
    [Required,MinLength(14),MaxLength(256),DataType(DataType.Password)] public string NewPassword { get; set; }="";
}
