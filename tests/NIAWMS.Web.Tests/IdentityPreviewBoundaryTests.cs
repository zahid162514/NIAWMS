using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Identity;
using NIAWMS.PreviewHost;

namespace NIAWMS.Web.Tests;
public sealed class IdentityPreviewBoundaryTests
{
    [Theory][InlineData("login")][InlineData("mfa")][InlineData("password")][InlineData("reset")]
    [InlineData("accounts")][InlineData("organization")][InlineData("audit")]
    public async Task ReadOnlySamplesHaveNoIdentityOrAdminAdapter(string screen)
    {
        await using var factory=new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
        var response=await client.GetAsync("/preview/screens/"+screen);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=await response.Content.ReadAsStringAsync();
        Assert.Contains("Read-only presentation sample.",html);Assert.Contains("<fieldset disabled",html);
        Assert.Null(factory.Services.GetService<IAdministrationService>());
        Assert.DoesNotContain("__Host-Niawms-Preview=",string.Join(",",response.Headers.TryGetValues("Set-Cookie",out var values)?values:[]));
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/Admin/Accounts")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/Account/Login")).StatusCode);
    }
    [Theory][InlineData("SetupMfa")][InlineData("RecoveryCodes")][InlineData("ResetIssued")][InlineData("../accounts")]
    public async Task SecretAndUnlistedSamplesAreUnavailable(string screen)
    {
        await using var factory=new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b=>b.UseEnvironment("Development"));
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
        Assert.NotEqual(HttpStatusCode.OK,(await client.GetAsync("/preview/screens/"+screen)).StatusCode);
    }
}
