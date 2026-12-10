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

internal static class IdentityResultGuard
{
    public static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new RuleException(string.Join(",", result.Errors.Select(x => x.Code)));
    }
}
