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

public sealed class PrincipalFactory(UserManager<ApplicationUser> users, RoleManager<IdentityRole<Guid>> roles,
    IOptions<IdentityOptions> options, IClock clock) : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<Guid>>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim("authorization_version", user.AuthorizationVersion.ToString(CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim("absolute_issued", clock.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
        return identity;
    }
}

