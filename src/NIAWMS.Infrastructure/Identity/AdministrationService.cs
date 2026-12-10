using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Organization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Identity;

public sealed class AdministrationService(NiawmsDbContext db, UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<Guid>> roleManager, ICurrentActor current, IUnitOfWork unit, IAuditWriter audit) : IAdministrationService, IAdminBootstrap
{
    private async Task<ActorContext> AdminAsync()
    {
        var actor = await current.RequireAsync(); AccountPolicy.RequireAdministrator(actor); return actor;
    }
    private static string Name(string value) => value.Trim().Length is >= 1 and <= 160 ? value.Trim() : throw new RuleException("InvalidName");
    private static void ValidateRoles(string[] roles)
    {
        if (roles.Length == 0 || roles.Distinct().Count() != roles.Length || roles.Except(Roles.All).Any())
            throw new RuleException("InvalidRoles");
    }
    private static string Reason(string value) => value.Trim().Length is >= 1 and <= 500 ? value.Trim() : throw new RuleException("ReasonRequired");

    public async Task<IReadOnlyList<AccountSummary>> AccountsAsync()
    {
        await AdminAsync();
        var list = await db.Users.OrderBy(x => x.UserName).Take(100).ToListAsync();
        var result = new List<AccountSummary>();
        foreach (var u in list) result.Add(new(u.Id, u.UserName!, u.IsActive, u.MustChangePassword, u.TwoFactorEnabled, (await users.GetRolesAsync(u)).ToArray()));
        return result;
    }

    public async Task<Guid> CreateAccountAsync(string userName, string initialPassword, string[] roles, Guid? employeeId)
    {
        var actor = await AdminAsync(); ValidateRoles(roles);
        return await unit.ExecuteAsync(async () =>
        {
            var employee = employeeId is null ? null : await db.Employees.SingleOrDefaultAsync(x => x.Id == employeeId && x.IsActive);
            if (employeeId is not null && (employee is null || employee.UserId is not null)) throw new RuleException("EmployeeUnavailable");
            if (roles.Any(x => x != Roles.Administrator) && employee is null) throw new RuleException("ActiveEmployeeRequired");
            var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = Name(userName) };
            IdentityResultGuard.Require(await users.CreateAsync(user, initialPassword));
            IdentityResultGuard.Require(await users.AddToRolesAsync(user, roles));
            if (employee is not null) employee.UserId = user.Id;
            audit.Stage(actor.UserId, "AccountCreated", "Account", user.Id, string.Join(",", roles));
            return user.Id;
        });
    }

    private async Task<ApplicationUser> FindAsync(Guid id) => await users.FindByIdAsync(id.ToString()) ?? throw new RuleException("NotFound");
    private async Task ProtectLastAdminAsync(ApplicationUser user, bool remainsActiveAdministrator)
    {
        var wasAdmin = user.IsActive && await users.IsInRoleAsync(user, Roles.Administrator);
        var role = await db.Roles.SingleAsync(x => x.Name == Roles.Administrator);
        var count = await db.UserRoles.Where(x => x.RoleId == role.Id).Join(db.Users.Where(x => x.IsActive), x => x.UserId, u => u.Id, (x, u) => u.Id).CountAsync();
        OrganizationRules.RequireAdministratorSurvives(wasAdmin && !remainsActiveAdministrator, count);
    }

    public async Task ChangeAccessAsync(Guid userId, bool isActive, string[] roles, string reason)
    {
        var actor = await AdminAsync(); ValidateRoles(roles); reason = Reason(reason);
        await unit.ExecuteAsync(async () =>
        {
            var user = await FindAsync(userId);
            await ProtectLastAdminAsync(user, isActive && roles.Contains(Roles.Administrator));
            if (roles.Any(x => x != Roles.Administrator) && !await db.Employees.AnyAsync(x => x.UserId == userId && x.IsActive))
                throw new RuleException("ActiveEmployeeRequired");
            var priorRoles = await users.GetRolesAsync(user);
            IdentityResultGuard.Require(await users.RemoveFromRolesAsync(user, priorRoles.Except(roles)));
            IdentityResultGuard.Require(await users.AddToRolesAsync(user, roles.Except(priorRoles)));
            user.IsActive = isActive; user.AuthorizationVersion++;
            IdentityResultGuard.Require(await users.UpdateSecurityStampAsync(user));
            IdentityResultGuard.Require(await users.UpdateAsync(user));
            foreach(var role in priorRoles.Except(roles)) audit.Stage(actor.UserId,"RoleRemoved","Account",user.Id,role);
            foreach(var role in roles.Except(priorRoles)) audit.Stage(actor.UserId,"RoleGranted","Account",user.Id,role);
            audit.Stage(actor.UserId, isActive ? "AccountEnabled" : "AccountDisabled", "Account", user.Id, reason);
            return true;
        });
    }

    public async Task<string> IssueResetAsync(Guid userId, string reason)
    {
        var actor = await AdminAsync(); reason = Reason(reason);
        return await unit.ExecuteAsync(async () =>
        {
            var user = await FindAsync(userId);
            user.AuthorizationVersion++; user.MustChangePassword = true;
            IdentityResultGuard.Require(await users.UpdateSecurityStampAsync(user));
            IdentityResultGuard.Require(await users.UpdateAsync(user));
            audit.Stage(actor.UserId, "PasswordResetIssued", "Account", user.Id, reason);
            return await users.GeneratePasswordResetTokenAsync(user);
        });
    }

    public async Task ResetMfaAsync(Guid userId, string reason, bool identityVerified)
    {
        var actor = await AdminAsync(); reason = Reason(reason);
        if (!identityVerified || userId == actor.UserId) throw new RuleException("IndependentIdentityVerificationRequired");
        await unit.ExecuteAsync(async () =>
        {
            var user = await FindAsync(userId);
            IdentityResultGuard.Require(await users.SetTwoFactorEnabledAsync(user, false));
            IdentityResultGuard.Require(await users.ResetAuthenticatorKeyAsync(user));
            _ = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 0);
            user.AuthorizationVersion++;
            IdentityResultGuard.Require(await users.UpdateSecurityStampAsync(user));
            IdentityResultGuard.Require(await users.UpdateAsync(user));
            audit.Stage(actor.UserId, "MfaResetAfterIdentityVerification", "Account", userId, reason);
            return true;
        });
    }

    public async Task<OrganizationSnapshot> OrganizationAsync()
    {
        await AdminAsync();
        return new(await db.Departments.OrderBy(x => x.Code).Take(100).Select(x => new DepartmentSummary(x.Id,x.Code,x.Name,x.IsActive)).ToListAsync(),
            await db.Employees.OrderBy(x => x.EmployeeCode).Take(100).Select(x => new EmployeeSummary(x.Id,x.EmployeeCode,x.DisplayName,x.DepartmentId,x.UserId,x.IsActive)).ToListAsync());
    }

    public async Task SaveDepartmentAsync(Guid? id, string code, string name, bool isActive)
    {
        var actor = await AdminAsync(); code = OrganizationRules.NormalizeCode(code); name = Name(name);
        await unit.ExecuteAsync(async () =>
        {
            var department = id is null ? new Department() : await db.Departments.SingleOrDefaultAsync(x => x.Id == id) ?? throw new RuleException("NotFound");
            if (!isActive && await db.Employees.AnyAsync(x => x.DepartmentId == department.Id && x.IsActive)) throw new RuleException("DepartmentHasActiveEmployees");
            department.Code = code; department.Name = name; department.IsActive = isActive;
            if (id is null) db.Departments.Add(department);
            audit.Stage(actor.UserId,"DepartmentSaved","Department",department.Id); return true;
        });
    }

    public async Task SaveEmployeeAsync(Guid? id, string code, string name, Guid departmentId, Guid? userId, bool isActive)
    {
        var actor = await AdminAsync(); code = OrganizationRules.NormalizeCode(code); name = Name(name);
        await unit.ExecuteAsync(async () =>
        {
            if (!await db.Departments.AnyAsync(x => x.Id == departmentId && x.IsActive)) throw new RuleException("ActiveDepartmentRequired");
            var employee = id is null ? new Employee() : await db.Employees.SingleOrDefaultAsync(x => x.Id == id) ?? throw new RuleException("NotFound");
            if (id is not null && employee.UserId != userId) throw new RuleException("EmployeeAccountLinkIsImmutable");
            if (userId is not null && !await db.Users.AnyAsync(x => x.Id == userId)) throw new RuleException("AccountNotFound");
            employee.EmployeeCode = code; employee.DisplayName = name; employee.DepartmentId = departmentId; employee.IsActive = isActive; employee.UserId = userId;
            if (id is null) db.Employees.Add(employee);
            if (userId is not null)
            {
                var user = await FindAsync(userId.Value); user.AuthorizationVersion++;
                IdentityResultGuard.Require(await users.UpdateSecurityStampAsync(user));
                IdentityResultGuard.Require(await users.UpdateAsync(user));
            }
            audit.Stage(actor.UserId,"EmployeeSaved","Employee",employee.Id); return true;
        });
    }

    public async Task<IReadOnlyList<AuditSummary>> AuditAsync(int page)
    {
        await AdminAsync(); page = Math.Clamp(page,1,10000);
        return await db.AuditEvents.AsNoTracking().Where(x=>x.EntityType=="Account" || x.EntityType=="Department" || x.EntityType=="Employee")
            .OrderByDescending(x => x.AtUtc).ThenBy(x => x.Id).ReadPage(page)
            .Select(x => new AuditSummary(x.AtUtc,x.ActorId,x.Action,x.EntityType,x.EntityId,x.Reason)).ToListAsync();
    }

    public Task<Guid> CreateAsync(string userName, string password) => unit.ExecuteAsync(async () =>
    {
        if (await db.Users.AnyAsync()) throw new RuleException("BootstrapAlreadyCompleted");
        foreach (var role in Roles.All) if (!await roleManager.RoleExistsAsync(role)) IdentityResultGuard.Require(await roleManager.CreateAsync(new IdentityRole<Guid>(role)));
        var user = new ApplicationUser { Id=Guid.NewGuid(), UserName=Name(userName) };
        IdentityResultGuard.Require(await users.CreateAsync(user,password));
        IdentityResultGuard.Require(await users.AddToRoleAsync(user,Roles.Administrator));
        audit.Stage(user.Id,"AdministratorBootstrapped","Account",user.Id); return user.Id;
    });

    public async Task<string> RecoverAsync(string userName)
    {
        return await unit.ExecuteAsync(async () =>
        {
            var user = await users.FindByNameAsync(userName) ?? throw new RuleException("AccountNotFound");
            if (!await users.IsInRoleAsync(user,Roles.Administrator)) throw new RuleException("AdministratorRequired");
            IdentityResultGuard.Require(await users.SetTwoFactorEnabledAsync(user,false));
            IdentityResultGuard.Require(await users.ResetAuthenticatorKeyAsync(user));
            _ = await users.GenerateNewTwoFactorRecoveryCodesAsync(user,0);
            user.IsActive=true; user.MustChangePassword=true; user.AuthorizationVersion++;
            IdentityResultGuard.Require(await users.UpdateSecurityStampAsync(user));
            IdentityResultGuard.Require(await users.SetLockoutEndDateAsync(user,null));
            IdentityResultGuard.Require(await users.UpdateAsync(user));
            audit.Stage(user.Id,"EmergencyAdministratorRecovery","Account",user.Id,"Elevated offline operator recovery");
            return await users.GeneratePasswordResetTokenAsync(user);
        });
    }
}
