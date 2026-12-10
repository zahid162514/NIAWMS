using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;

namespace NIAWMS.Web.Security;

// Production only: the synthetic preview keeps its independent host and policies.
internal static class ProductionStartup
{
    internal static void AddSecurity(WebApplicationBuilder builder)
    {
        var protection = builder.Services.AddDataProtection().SetApplicationName("NIAWMS");
        if (OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi();
        var keyPath = builder.Configuration["DataProtection:KeyPath"];
        if (!string.IsNullOrWhiteSpace(keyPath)) protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
        builder.Services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode=StatusCodes.Status429TooManyRequests;
            o.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit=15, Window=TimeSpan.FromMinutes(1), QueueLimit=0 }));
        });
    }

    internal static void ConfigurePipeline(WebApplication app)
    {
        app.UseExceptionHandler("/Home/Error");
        if (!app.Environment.IsDevelopment()) app.UseHsts();
        app.UseHttpsRedirection();
        app.Use(async (context,next) =>
        {
            context.Response.Headers.ContentSecurityPolicy="default-src 'self'; style-src 'self'; script-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            context.Response.Headers.XContentTypeOptions="nosniff";
            context.Response.Headers["Referrer-Policy"]="same-origin";
            context.Response.Headers.CacheControl="no-store";
            await next();
        });
        app.Use(async(context,next)=>
        {
            if(app.Configuration.GetValue<bool>("Operations:ReadOnly")&&context.Request.Method is not ("GET" or "HEAD" or "OPTIONS"))
            {context.Response.StatusCode=503;await context.Response.WriteAsync("The workspace is read only.");return;}
            if(app.Configuration.GetValue<bool>("Operations:MaintenanceMode")&&!context.Request.Path.StartsWithSegments("/health/live"))
            {context.Response.StatusCode=503;await context.Response.WriteAsync("The workspace is undergoing maintenance.");return;}
            await next();
        });
        app.UseNiawmsStaticAssets(); app.UseRouting(); app.UseRateLimiter(); app.UseAuthentication(); app.UseAuthorization();
        app.MapGet("/health/live",()=>Results.Ok(new { status="alive" })).AllowAnonymous();
        app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}");
    }
}
