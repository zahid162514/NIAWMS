using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Catalog;
using NIAWMS.Web.Controllers;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NIAWMS.Web.Features.Administration;

public sealed record AccountsPage(IReadOnlyList<AccountSummary> Accounts, OrganizationSnapshot Organization,
    string? Action = null, Guid? Target = null, object? Draft = null, AdminDirectoryQuery? Query = null);
public sealed record OrganizationPage(OrganizationSnapshot Organization, DepartmentInput? Department = null, EmployeeInput? Employee = null, AdminDirectoryQuery? Query = null);
public sealed record DepartmentEditor(DepartmentInput Input, bool Invalid);
public sealed record EmployeeEditor(EmployeeInput Input, OrganizationSnapshot Organization, bool Invalid);
public sealed record AuditPage(IReadOnlyList<AuditSummary> Entries, int Page);

public sealed record AdminDirectoryQuery(string Search = "", string State = "all", int Page = 1,
    string Section = "departments", string Mode = "list", Guid? Selected = null)
{
    public const int PageSize = 20;
    public static AdminDirectoryQuery Create(string? search, string? state, int page, string? section, string? mode, Guid? selected)
    {
        var term = (search ?? "").Trim();
        return new(term[..Math.Min(term.Length, 160)],
            state is "active" or "inactive" ? state : "all", Math.Clamp(page, 1, 10000),
            section == "employees" ? "employees" : "departments",
            mode is "create" or "access" or "password" or "mfa" or "edit" ? mode : "list", selected);
    }
    public bool Matches(bool active, params string?[] terms) =>
        (State == "all" || active == (State == "active")) &&
        (Search.Length == 0 || terms.Any(t => t?.Contains(Search, StringComparison.OrdinalIgnoreCase) == true));
    public NIAWMS.Application.Common.Pagination.Page<T> Slice<T>(IEnumerable<T> filtered)
    {
        var rows = filtered.ToArray();
        return new(rows.Skip((Page - 1) * PageSize).Take(PageSize).ToArray(), rows.Length, Page, PageSize);
    }
}
public sealed record AccountEditor(AccountSummary Account, string Mode, object? Draft, bool Invalid);

public static class IdentityPresentation
{
    public static TagBuilder IdentityFieldError(this IHtmlHelper html,string field,string prefix,bool visible)
    {
        var span=new TagBuilder("span");span.Attributes["id"]=prefix+field+"-error";span.AddCssClass("field-error");
        if(visible && html.ViewData.ModelState.TryGetValue(field,out var state))
            span.InnerHtml.Append(string.Join(" ",state.Errors.Select(x=>x.ErrorMessage)));
        return span;
    }
    public static string Role(string role) => role switch
    {
        "SystemAdministrator" => "System administrator", "WarehouseManager" => "Warehouse manager",
        "WarehouseOperator" => "Warehouse operator", "DepartmentManager" => "Department manager",
        "Employee" => "Employee", "Auditor" => "Auditor", _ => "Unrecognized role"
    };
    public static string Event(string action) => action switch
    {
        "AccountCreated" => "Account created", "AccountEnabled" => "Account enabled", "AccountDisabled" => "Account disabled",
        "RoleGranted" => "Role granted", "RoleRemoved" => "Role removed", "PasswordResetIssued" => "Password reset issued",
        "MfaResetAfterIdentityVerification" => "MFA reset after identity verification", "DepartmentSaved" => "Department saved",
        "EmployeeSaved" => "Employee saved", "PasswordChanged" => "Password changed", "PasswordResetCompleted" => "Password reset completed",
        "MfaEnrollmentStarted" => "MFA enrollment started", "MfaEnrolled" => "MFA enrolled",
        "AdministratorBootstrapped" => "Administrator initialized", "EmergencyAdministratorRecovery" => "Emergency administrator recovery",
        _ => "Security event"
    };
    public static string Error(string code) => code switch
    {
        "LastAdministrator" => "Keep at least one active system administrator. Assign another administrator before changing this account.",
        "ActiveEmployeeRequired" => "Business roles require an active employee linked to the account.",
        "EmployeeUnavailable" => "That employee is inactive or already linked. Choose an available employee.",
        "DepartmentHasActiveEmployees" => "Move or deactivate this department’s active employees before deactivating it.",
        "ActiveDepartmentRequired" => "Choose an active department.",
        "IndependentIdentityVerificationRequired" => "Use the independent identity verification process. You cannot reset your own MFA here.",
        "InvalidRoles" => "Select at least one of the available roles, with no duplicates.",
        "InvalidCode" => "Use letters, numbers, hyphens or underscores for the code, up to 64 characters.",
        "DuplicateUserName" => "That username is already in use. Choose another username.",
        "DuplicateCode" => "That code is already in use. Choose another code.",
        "Conflict" => "The record changed or conflicts with another record. Review the current details before trying again.",
        "InvalidReset" => "The reset could not be completed. Check the username and token, or ask your administrator for a new token.",
        "PasswordMustChange" => "Choose a different password from your current password.",
        "InvalidMfaCode" => "That code could not be verified. Enter the current code from your authenticator.",
        _ => "The change could not be completed. Check the information and try again. Passwords must meet the account policy."
    };
}
