using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Web.Security;
namespace NIAWMS.Web;

public static class WebPresentation
{
    public static IApplicationBuilder UseNiawmsStaticAssets(this IApplicationBuilder app)=>app.UseStaticFiles(new StaticFileOptions
    {
        OnPrepareResponse=context=>
        {
            // Only the immutable, versioned public font is cacheable. HTML and user data stay no-store.
            if(context.Context.Request.Path=="/fonts/inter/InterVariable.v4.1.woff2")
                context.Context.Response.Headers.CacheControl="public,max-age=31536000,immutable";
        }
    });

    public static IMvcBuilder AddNiawmsPresentation(this IServiceCollection services,string csrfCookieName="__Host-Niawms-Csrf")
    {
        services.AddScoped<SessionRequirementsFilter>();
        services.AddAuthorization(o=>o.FallbackPolicy=new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddAntiforgery(o=>{o.Cookie.Name=csrfCookieName;o.Cookie.SecurePolicy=CookieSecurePolicy.Always;o.Cookie.HttpOnly=true;});
        return services.AddControllersWithViews(o=>
        {
            o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            o.Filters.AddService<SessionRequirementsFilter>();
        }).AddApplicationPart(typeof(Controllers.AssetsController).Assembly);
    }
}
