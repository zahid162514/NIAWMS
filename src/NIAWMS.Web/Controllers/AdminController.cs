using NIAWMS.Web.Features.Administration;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;


namespace NIAWMS.Web.Controllers;

[Authorize(Roles=Roles.Administrator)]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdminController(IAdministrationService administration) : Controller
{
    [HttpGet] public async Task<IActionResult> Accounts(string? search=null, string? state=null, int page=1, string? mode=null, Guid? selected=null) =>
        await AccountPage(query:AdminDirectoryQuery.Create(search,state,page,null,mode,selected));
    [HttpPost] public async Task<IActionResult> CreateAccount(CreateAccountInput input)
    {
        if (ModelState.IsValid) try
        {
            await administration.CreateAccountAsync(input.UserName,input.InitialPassword,input.Roles,input.EmployeeId);
            return Saved(nameof(Accounts),"Account created. Share its initial password through the verified private channel.");
        }
        catch (RuleException error) when (Recover(error)) { }
        input.InitialPassword=""; ModelState.SetModelValue(nameof(input.InitialPassword),(string?)null,null);
        return await AccountPage(nameof(CreateAccount),null,input,true);
    }
    [HttpPost] public async Task<IActionResult> ChangeAccess(AccessInput input)
    {
        if (ModelState.IsValid) try
        {
            await administration.ChangeAccessAsync(input.UserId,input.IsActive,input.Roles,input.Reason);
            return Saved(nameof(Accounts),"Access updated. Existing sessions have been revoked.");
        }
        catch (RuleException error) when (Recover(error)) { }
        return await AccountPage(nameof(ChangeAccess),input.UserId,input,true);
    }
    [HttpPost] public async Task<IActionResult> IssueReset(ReasonInput input)
    {
        if (ModelState.IsValid) try { return View("ResetIssued",await administration.IssueResetAsync(input.UserId,input.Reason)); }
        catch (RuleException error) when (Recover(error)) { }
        return await AccountPage(nameof(IssueReset),input.UserId,input,true);
    }
    [HttpPost] public async Task<IActionResult> ResetMfa(ReasonInput input, bool identityVerified)
    {
        if (!identityVerified) ModelState.AddModelError("identityVerified","Complete independent identity verification before resetting MFA.");
        if (ModelState.IsValid) try
        {
            await administration.ResetMfaAsync(input.UserId,input.Reason,identityVerified);
            return Saved(nameof(Accounts),"MFA reset. Existing sessions have been revoked; enrollment is required again.");
        }
        catch (RuleException error) when (Recover(error)) { }
        return await AccountPage(nameof(ResetMfa),input.UserId,input,true);
    }
    [HttpGet] public async Task<IActionResult> Organization(string? search=null, string? state=null, int page=1, string? section=null, string? mode=null, Guid? selected=null) =>
        View(new OrganizationPage(await administration.OrganizationAsync(),Query:AdminDirectoryQuery.Create(search,state,page,section,mode,selected)));
    [HttpPost] public async Task<IActionResult> SaveDepartment(DepartmentInput input)
    {
        if (ModelState.IsValid) try
        {
            await administration.SaveDepartmentAsync(input.Id,input.Code,input.Name,input.IsActive);
            return Saved(nameof(Organization),"Department saved.");
        }
        catch (RuleException error) when (Recover(error)) { }
        if (Response.StatusCode<400) Response.StatusCode=400;
        return View("Organization",new OrganizationPage(await administration.OrganizationAsync(),input));
    }
    [HttpPost] public async Task<IActionResult> SaveEmployee(EmployeeInput input)
    {
        // Account links are assigned by CreateAccount. Never accept a submitted link here.
        var organization=await administration.OrganizationAsync();
        var userId=input.Id is {} id
            ? (organization.Employees.SingleOrDefault(x=>x.Id==id) ?? throw new RuleException("NotFound")).UserId : null;
        if (input.DepartmentId==Guid.Empty) ModelState.AddModelError(nameof(input.DepartmentId),"Choose an active department.");
        if (ModelState.IsValid) try
        {
            await administration.SaveEmployeeAsync(input.Id,input.Code,input.Name,input.DepartmentId,userId,input.IsActive);
            TempData["AdminSaved"]="Employee saved. Linked account sessions have been revoked.";
            return RedirectToAction(nameof(Organization),new { section="employees" });
        }
        catch (RuleException error) when (Recover(error)) { }
        if (Response.StatusCode<400) Response.StatusCode=400;
        return View("Organization",new OrganizationPage(organization,Employee:input));
    }
    [HttpGet] public async Task<IActionResult> Audit(int page=1)
    {
        page=Math.Clamp(page,1,10000); return View(new AuditPage(await administration.AuditAsync(page),page));
    }
    private bool Recover(RuleException error)
    {
        if (error.Code is "Forbidden" or "NotFound") return false;
        var field=error.Code switch { "InvalidRoles"=>"Roles","DuplicateUserName"=>"UserName","EmployeeUnavailable"=>"EmployeeId","ActiveDepartmentRequired"=>"DepartmentId","InvalidCode"=>"Code","InvalidName"=>"Name","ReasonRequired"=>"Reason",_=>"" };
        ModelState.AddModelError(field,IdentityPresentation.Error(error.Code));
        Response.StatusCode=error.Code is "Conflict" or "DuplicateCode" or "DuplicateUserName"?409:400;
        return true;
    }
    private IActionResult Saved(string action,string message) { TempData["AdminSaved"]=message; return RedirectToAction(action); }
    private async Task<IActionResult> AccountPage(string? action=null,Guid? target=null,object? draft=null,bool invalid=false,AdminDirectoryQuery? query=null)
    {
        if(invalid && Response.StatusCode<400) Response.StatusCode=400;
        return View("Accounts",new AccountsPage(await administration.AccountsAsync(),await administration.OrganizationAsync(),action,target,draft,query));
    }
}
public sealed class CreateAccountInput
{
    [Required,MaxLength(160)] public string UserName { get; set; }="";
    [Required,MinLength(14),MaxLength(256)] public string InitialPassword { get; set; }="";
    [Required,MinLength(1)] public string[] Roles { get; set; }=[];
    public Guid? EmployeeId { get; set; }
}
public sealed class AccessInput
{
    public Guid UserId { get; set; }
    public bool IsActive { get; set; }
    [Required,MinLength(1)] public string[] Roles { get; set; }=[];
    [Required,MaxLength(500)] public string Reason { get; set; }="";
}
public sealed class ReasonInput
{
    public Guid UserId { get; set; }
    [Required,MaxLength(500)] public string Reason { get; set; }="";
}
public sealed class DepartmentInput
{
    public Guid? Id { get; set; }
    [Required,MaxLength(64)] public string Code { get; set; }="";
    [Required,MaxLength(160)] public string Name { get; set; }="";
    public bool IsActive { get; set; }=true;
}
public sealed class EmployeeInput
{
    public Guid? Id { get; set; }
    [Required,MaxLength(64)] public string Code { get; set; }="";
    [Required,MaxLength(160)] public string Name { get; set; }="";
    public Guid DepartmentId { get; set; }
    public bool IsActive { get; set; }=true;
}
