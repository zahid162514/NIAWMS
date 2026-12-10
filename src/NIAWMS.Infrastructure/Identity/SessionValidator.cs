using NIAWMS.Application.Common.Abstractions;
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

public sealed class SessionValidator(NiawmsDbContext db, IClock clock)
{
    public async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var idText = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(idText, out var id)) { await RejectAsync(context); return; }
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        var stampClaim = context.Principal?.FindFirstValue("AspNet.Identity.SecurityStamp");
        var version = context.Principal?.FindFirstValue("authorization_version");
        var absolute = context.Principal?.FindFirstValue("absolute_issued");
        var snapshot=user is null ? null : new SessionSnapshot(user.IsActive,user.SecurityStamp,user.AuthorizationVersion,user.TwoFactorEnabled);
        if (!SessionPolicy.IsCurrent(snapshot,stampClaim,version,absolute,context.Principal?.FindFirstValue("amr")=="mfa",clock.UtcNow))
            await RejectAsync(context);
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
    }
}

