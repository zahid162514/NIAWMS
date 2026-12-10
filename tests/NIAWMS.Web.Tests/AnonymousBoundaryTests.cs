using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
namespace NIAWMS.Web.Tests;
public sealed class AnonymousBoundaryTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient client;
    public AnonymousBoundaryTests(WebApplicationFactory<Program> factory) => client=factory.CreateClient(new(){AllowAutoRedirect=false,BaseAddress=new Uri("https://localhost")});
    [Theory][InlineData("/")][InlineData("/Admin/Accounts")][InlineData("/Admin/Organization")][InlineData("/Admin/Audit")]
    public async Task ProtectedContentRequiresAuthentication(string url)
    {
        var response=await client.GetAsync(url); Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        Assert.Contains("/Account/Login",response.Headers.Location!.OriginalString);
    }
    [Fact] public async Task LoginRejectsMissingCsrfBeforeDatabaseAccess()
    {
        var response=await client.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"UserName","synthetic"},{"Password","invalid fixture"}}));
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
    }
    [Fact] public async Task LoginReturnUrlCannotPointToAnotherHost()
    {
        var response=await client.GetAsync("/Account/Login?returnUrl=https://example.invalid");
        var html=await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK,response.StatusCode); Assert.DoesNotContain("example.invalid",html);
        Assert.Contains("__RequestVerificationToken",html);
        Assert.Contains("frame-ancestors 'none'",response.Headers.GetValues("Content-Security-Policy").Single());
    }
    [Theory][InlineData("/Account/Register")][InlineData("/Identity/Account/Register")]
    public async Task NoPublicRegistrationIsAvailable(string url)
    {
        var response=await client.GetAsync(url); Assert.NotEqual(HttpStatusCode.OK,response.StatusCode);
    }
    [Fact] public async Task HealthContainsNoInternalConfiguration()
    {
        var response=await client.GetAsync("/health/live");
        Assert.Equal("{\"status\":\"alive\"}",await response.Content.ReadAsStringAsync());
    }
}
