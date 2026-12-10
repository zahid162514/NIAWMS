using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
namespace NIAWMS.Web.Tests;

public sealed class RoleBoundaryTests
{
    [Theory][InlineData("/Admin/Accounts")][InlineData("/Admin/Organization")][InlineData("/Admin/Audit")]
    public async Task AuthenticatedEmployeeCannotReadAdministration(string path)
    {
        await using var factory=CreateFactory();
        var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(path)).StatusCode);
    }
    [Fact] public async Task ForgedAdministratorPostIsDeniedByRoleBeforeAction()
    {
        await using var factory=CreateFactory();
        var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
        var response=await client.PostAsync("/Admin/CreateAccount",new FormUrlEncodedContent(new Dictionary<string,string>{{"Roles","SystemAdministrator"},{"UserName","forged"}}));
        Assert.Equal(HttpStatusCode.Forbidden,response.StatusCode);
    }
    private static WebApplicationFactory<Program> CreateFactory() => new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.ConfigureServices(s=>
        s.AddAuthentication(o=>{o.DefaultAuthenticateScheme="Fixture";o.DefaultChallengeScheme="Fixture";o.DefaultForbidScheme="Fixture";})
            .AddScheme<AuthenticationSchemeOptions,EmployeeFixtureHandler>("Fixture",_=>{})));
}

public sealed class EmployeeFixtureHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
        new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,Guid.NewGuid().ToString()),new Claim(ClaimTypes.Role,"Employee")],"Fixture")),"Fixture")));
}
