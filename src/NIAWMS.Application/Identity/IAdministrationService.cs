using NIAWMS.Application.Organization;
namespace NIAWMS.Application.Identity;

public interface IAdministrationService
{
    Task<IReadOnlyList<AccountSummary>> AccountsAsync();
    Task<Guid> CreateAccountAsync(string userName, string initialPassword, string[] roles, Guid? employeeId);
    Task ChangeAccessAsync(Guid userId, bool isActive, string[] roles, string reason);
    Task<string> IssueResetAsync(Guid userId, string reason);
    Task ResetMfaAsync(Guid userId, string reason, bool identityVerified);
    Task<OrganizationSnapshot> OrganizationAsync();
    Task SaveDepartmentAsync(Guid? id, string code, string name, bool isActive);
    Task SaveEmployeeAsync(Guid? id, string code, string name, Guid departmentId, Guid? userId, bool isActive);
    Task<IReadOnlyList<AuditSummary>> AuditAsync(int page);
}

