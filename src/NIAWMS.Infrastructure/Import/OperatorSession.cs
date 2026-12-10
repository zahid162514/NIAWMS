using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Import;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Identity;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Import;
// Registered as current actor only for the console command. No HTTP authentication handler or public login route.
public sealed class OperatorSession(UserManager<ApplicationUser> users,
    IUserClaimsPrincipalFactory<ApplicationUser> principals,IHttpContextAccessor http,NiawmsDbContext db,IClock clock):IOperatorAuthenticator,ICurrentActor
{
    private Guid? userId;private string? stamp;private int version;private DateTimeOffset verifiedAt;private ClaimsPrincipal? verifiedPrincipal;
    public async Task AuthenticateAsync(string userName,string password,Func<Task<string>> readMfa)
    {
        userId=null;verifiedPrincipal=null;
        var user=await users.FindByNameAsync(userName);
        if(user is null||!user.IsActive||user.MustChangePassword||!user.TwoFactorEnabled)throw new RuleException("OperatorAuthenticationFailed");
        if(await users.IsLockedOutAsync(user))throw new RuleException("OperatorAuthenticationFailed");
        if(!await users.CheckPasswordAsync(user,password))
        {await users.AccessFailedAsync(user);throw new RuleException("OperatorAuthenticationFailed");}
        var code=(await readMfa()).Replace(" ","",StringComparison.Ordinal).Replace("-","",StringComparison.Ordinal);
        if(!await users.VerifyTwoFactorTokenAsync(user,TokenOptions.DefaultAuthenticatorProvider,code))
        {await users.AccessFailedAsync(user);throw new RuleException("OperatorAuthenticationFailed");}
        var reset=await users.ResetAccessFailedCountAsync(user);if(!reset.Succeeded)throw new RuleException("OperatorAuthenticationFailed");
        var principal=await principals.CreateAsync(user);((ClaimsIdentity)principal.Identity!).AddClaim(new("amr","mfa"));
        verifiedPrincipal=principal;userId=user.Id;stamp=user.SecurityStamp;version=user.AuthorizationVersion;verifiedAt=clock.UtcNow;
    }
    public async Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default)
    {
        if(userId is null)throw new RuleException("Forbidden");
        if(clock.UtcNow-verifiedAt>TimeSpan.FromMinutes(30))throw new RuleException("OperatorSessionExpired");
        var fresh=await db.Users.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==userId,cancellationToken);
        if(fresh is null||!fresh.IsActive||fresh.MustChangePassword||!fresh.TwoFactorEnabled||fresh.SecurityStamp!=stamp||fresh.AuthorizationVersion!=version
            ||clock.UtcNow-verifiedAt>TimeSpan.FromMinutes(30)||await users.IsLockedOutAsync(fresh))throw new RuleException("OperatorSessionExpired");
        // HttpContextAccessor is AsyncLocal: do not depend on a context set by a prior awaited login call.
        http.HttpContext=new DefaultHttpContext{User=verifiedPrincipal!};
        try{return await new CurrentActor(http,db,users).RequireAsync(cancellationToken);}
        finally{http.HttpContext=null;}
    }
}
