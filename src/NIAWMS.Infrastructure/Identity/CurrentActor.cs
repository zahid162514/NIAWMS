using NIAWMS.Application.Common.Authorization;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Identity;

public sealed class CurrentActor(IHttpContextAccessor accessor, NiawmsDbContext db, UserManager<ApplicationUser> users) : ICurrentActor
{
    public async Task<ActorContext> RequireAsync(CancellationToken cancellationToken = default)
    {
        var principal = accessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true || !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            throw new RuleException("Forbidden");
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null || !user.IsActive || user.MustChangePassword) throw new RuleException("Forbidden");
        var roles = await users.GetRolesAsync(user);
        var employee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == id, cancellationToken);
        if (!roles.Contains(Roles.Administrator) && roles.Any(x => x != Roles.Administrator) && (employee is null || !employee.IsActive))
            throw new RuleException("ActiveEmployeeRequired");
        var permissions = new HashSet<string>();
        if (roles.Contains(Roles.Administrator)) permissions.Add("Accounts.Manage");
        if(employee is {IsActive:true})
        {
            permissions.UnionWith(NIAWMS.Application.Catalog.CatalogPermissions.ForRoles(roles));
            permissions.UnionWith(NIAWMS.Application.Inventory.StockPermissions.ForRoles(roles));
            permissions.UnionWith(NIAWMS.Application.Requests.RequestPermissions.ForRoles(roles));
            permissions.UnionWith(NIAWMS.Application.Custody.CustodyPermissions.ForRoles(roles));
            permissions.UnionWith(NIAWMS.Application.Maintenance.MaintenancePermissions.ForRoles(roles));
            permissions.UnionWith(NIAWMS.Application.Reporting.ReportPermissions.ForRoles(roles));
        }
        return new ActorContext(id, employee?.Id, employee?.DepartmentId, permissions, principal.FindFirstValue("amr") == "mfa");
    }
}

