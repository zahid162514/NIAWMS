using NIAWMS.Application.Common.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Import;
using NIAWMS.Infrastructure.Persistence;
using System.Security.Claims;
namespace NIAWMS.Web.Tests;
public sealed class OperatorAuthenticationTests
{
    [Theory][InlineData("missing")][InlineData("inactive")][InlineData("change-password")][InlineData("no-mfa")][InlineData("bad-password")][InlineData("locked")][InlineData("bad-mfa")]
    public async Task OperatorLoginRejectsAccountPasswordLockoutAndMfaFailures(string failure)
    {
        using var users=new OperatorUsers{Failure=failure};var http=new HttpContextAccessor();using var db=Db();var session=new OperatorSession(users,new OperatorPrincipal(),http,db,new OperatorClock());var prompted=false;
        Assert.Equal("OperatorAuthenticationFailed",(await Assert.ThrowsAsync<RuleException>(()=>session.AuthenticateAsync("synthetic","synthetic-password",()=>{prompted=true;return Task.FromResult(failure=="bad-mfa"?"wrong":"123456");}))).Code);
        Assert.Equal(failure=="bad-mfa",prompted);Assert.Equal(failure is "bad-mfa" or "bad-password"?1:0,users.Failures);Assert.Null(http.HttpContext);
        Assert.Equal("Forbidden",(await Assert.ThrowsAsync<RuleException>(()=>session.RequireAsync())).Code);
    }
    [Fact]public async Task SuccessfulCredentialChallengeCreatesIdentityPrincipalAndMfaProofOnlyInConsoleSession()
    {
        using var users=new OperatorUsers();var http=new HttpContextAccessor();using var db=Db();var clock=new OperatorClock();var session=new OperatorSession(users,new OperatorPrincipal(),http,db,clock);
        await session.AuthenticateAsync("synthetic","synthetic-password",()=>Task.FromResult("123 456"));Assert.Null(http.HttpContext);Assert.Equal(1,users.Resets);
        clock.UtcNow=clock.UtcNow.AddMinutes(31);Assert.Equal("OperatorSessionExpired",(await Assert.ThrowsAsync<RuleException>(()=>session.RequireAsync())).Code);
        // Revalidation of this principal against real Identity/employee rows is a Day09 SQL gate.
    }
    private static NiawmsDbContext Db()=>new(new DbContextOptionsBuilder<NiawmsDbContext>().UseSqlServer("Server=not-used;Database=Offline;Integrated Security=true").Options);
}
internal sealed class OperatorClock:IClock{public DateTimeOffset UtcNow {get;set;}=DateTimeOffset.UtcNow;}
internal sealed class OperatorPrincipal:IUserClaimsPrincipalFactory<ApplicationUser>
{public Task<ClaimsPrincipal> CreateAsync(ApplicationUser user)=>Task.FromResult(new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,user.Id.ToString())],"IdentityFixture")));}
internal sealed class OperatorUsers():UserManager<ApplicationUser>(new OperatorUserStore(),Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance)
{
    public string Failure {get;init;}="";public int Failures {get;private set;}public int Resets {get;private set;}
    public ApplicationUser User {get;}=new(){Id=Guid.NewGuid(),UserName="synthetic",IsActive=true,MustChangePassword=false,TwoFactorEnabled=true,SecurityStamp="SYNTHETIC"};
    public override Task<ApplicationUser?> FindByNameAsync(string name)
    {User.IsActive=Failure!="inactive";User.MustChangePassword=Failure=="change-password";User.TwoFactorEnabled=Failure!="no-mfa";return Task.FromResult(Failure=="missing"?null:User);}
    public override Task<bool> IsLockedOutAsync(ApplicationUser user)=>Task.FromResult(Failure=="locked");
    public override Task<bool> CheckPasswordAsync(ApplicationUser user,string password)=>Task.FromResult(Failure!="bad-password");
    public override Task<bool> VerifyTwoFactorTokenAsync(ApplicationUser user,string provider,string token)=>Task.FromResult(token=="123456");
    public override Task<IdentityResult> AccessFailedAsync(ApplicationUser user){Failures++;return Task.FromResult(IdentityResult.Success);}
    public override Task<IdentityResult> ResetAccessFailedCountAsync(ApplicationUser user){Resets++;return Task.FromResult(IdentityResult.Success);}
}
internal sealed class OperatorUserStore:IUserStore<ApplicationUser>
{
    public void Dispose(){}
    public Task<string> GetUserIdAsync(ApplicationUser u,CancellationToken t)=>Task.FromResult(u.Id.ToString());
    public Task<string?> GetUserNameAsync(ApplicationUser u,CancellationToken t)=>Task.FromResult(u.UserName);
    public Task SetUserNameAsync(ApplicationUser u,string? name,CancellationToken t){u.UserName=name;return Task.CompletedTask;}
    public Task<string?> GetNormalizedUserNameAsync(ApplicationUser u,CancellationToken t)=>Task.FromResult(u.NormalizedUserName);
    public Task SetNormalizedUserNameAsync(ApplicationUser u,string? name,CancellationToken t){u.NormalizedUserName=name;return Task.CompletedTask;}
    public Task<IdentityResult> CreateAsync(ApplicationUser u,CancellationToken t)=>throw new NotSupportedException();
    public Task<IdentityResult> UpdateAsync(ApplicationUser u,CancellationToken t)=>throw new NotSupportedException();
    public Task<IdentityResult> DeleteAsync(ApplicationUser u,CancellationToken t)=>throw new NotSupportedException();
    public Task<ApplicationUser?> FindByIdAsync(string id,CancellationToken t)=>throw new NotSupportedException();
    public Task<ApplicationUser?> FindByNameAsync(string name,CancellationToken t)=>throw new NotSupportedException();
}
