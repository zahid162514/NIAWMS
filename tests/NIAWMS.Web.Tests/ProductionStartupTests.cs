using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;

namespace NIAWMS.Web.Tests;

public sealed class ProductionStartupTests
{
    [Fact]
    public async Task HealthIsAnonymousButNeverCacheable()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
        using var response = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"status\":\"alive\"}", await response.Content.ReadAsStringAsync());
        AssertSecurityHeaders(response);
    }

    [Theory]
    [InlineData("Operations:ReadOnly", "The workspace is read only.")]
    [InlineData("Operations:MaintenanceMode", "The workspace is undergoing maintenance.")]
    public async Task OperationalRejectionRetainsSecurityHeaders(string setting, string message)
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> { [setting] = "true" })));
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
        using var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(message, await response.Content.ReadAsStringAsync());
        AssertSecurityHeaders(response);
    }

    [Fact]
    public async Task LoginRateLimitRejectsSixteenthRequestWithoutAccessingSql()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
        for (var i = 0; i < 16; i++)
        {
            // Missing CSRF deliberately prevents credential processing on permitted requests.
            using var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>()));
            Assert.Equal(i < 15 ? HttpStatusCode.BadRequest : HttpStatusCode.TooManyRequests, response.StatusCode);
            AssertSecurityHeaders(response);
        }
    }

    [Fact]
    public async Task OnlyVersionedPublicFontReceivesImmutableCachePolicy()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
        using var font = await client.GetAsync("/fonts/inter/InterVariable.v4.1.woff2");
        using var css = await client.GetAsync("/css/core/foundation.css");
        Assert.Equal(HttpStatusCode.OK, font.StatusCode);
        Assert.Equal(HttpStatusCode.OK, css.StatusCode);
        Assert.True(font.Headers.CacheControl?.Public == true);
        Assert.Equal(TimeSpan.FromDays(365), font.Headers.CacheControl?.MaxAge);
        Assert.Contains(font.Headers.CacheControl!.Extensions, x => x.Name == "immutable");
        AssertSecurityHeaders(css);
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        Assert.Equal("default-src 'self'; style-src 'self'; script-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("same-origin", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.True(response.Headers.CacheControl?.NoStore == true);
    }
}
