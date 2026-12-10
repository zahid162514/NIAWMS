using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using System.Net;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Infrastructure.Catalog;
using NIAWMS.TestSupport;
using NIAWMS.Web;

namespace NIAWMS.PreviewHost;
public sealed class PreviewEntryPoint
{
public static async Task Main(string[] args)
{
var builder=WebApplication.CreateBuilder(args);
if(!builder.Environment.IsDevelopment()) throw new InvalidOperationException("Synthetic preview is Development-only.");
// Discard ambient appsettings, user secrets and connection settings. This host never registers SQL/Identity stores.
builder.Configuration.Sources.Clear();
builder.Configuration.AddInMemoryCollection(new Dictionary<string,string?>{{"AllowedHosts","localhost;127.0.0.1;[::1]"}});
builder.WebHost.UseStaticWebAssets();
builder.WebHost.ConfigureKestrel(options=>options.ListenLocalhost(7343,listen=>listen.UseHttps()));
builder.Services.AddHttpContextAccessor();
builder.Services.AddNiawmsPresentation("__Host-Niawms-Preview-Csrf").AddApplicationPart(typeof(NIAWMS.PreviewHost.PreviewController).Assembly);
builder.Services.AddDataProtection().SetApplicationName("NIAWMS.SyntheticPreview");
builder.Services.AddAuthentication("Preview").AddCookie("Preview",o=>
{
    o.Cookie.Name="__Host-Niawms-Preview"; o.Cookie.SecurePolicy=CookieSecurePolicy.Always;
    o.Cookie.HttpOnly=true; o.Cookie.SameSite=SameSiteMode.Strict; o.LoginPath="/preview"; o.AccessDeniedPath="/preview/denied";
});
builder.Services.AddSingleton<SyntheticWorkspace>();
builder.Services.AddSingleton<ICatalogStore>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddSingleton<IUnitOfWork>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddSingleton<IAuditWriter>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddSingleton<IClock>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddScoped<ICurrentActor,HttpSyntheticActor>();
builder.Services.AddScoped<IAccountService,SyntheticAccountState>();
builder.Services.AddScoped<ICatalogService,CatalogService>();
builder.Services.AddSingleton<NIAWMS.Application.Inventory.IStockStore>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddSingleton<NIAWMS.Application.Inventory.IReferenceGuard>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddSingleton<NIAWMS.Application.Common.Transactions.IIdempotentExecutor>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddScoped<NIAWMS.Application.Inventory.IStockPostingService,NIAWMS.Application.Inventory.StockPostingService>();
builder.Services.AddScoped<NIAWMS.Application.Inventory.IStockService,NIAWMS.Application.Inventory.StockService>();
builder.Services.AddSingleton<NIAWMS.Application.Inventory.IStockReviewStore>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddScoped<NIAWMS.Application.Inventory.IStockReviewService,NIAWMS.Application.Inventory.StockReviewService>();
builder.Services.AddSingleton<NIAWMS.Application.Requests.IRequestStore>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddSingleton<NIAWMS.Application.Organization.IPeopleDirectory>(s=>s.GetRequiredService<NIAWMS.Application.Requests.IRequestStore>());
builder.Services.AddScoped<NIAWMS.Application.Requests.IRequestService,NIAWMS.Application.Requests.RequestService>();
builder.Services.AddSingleton<NIAWMS.Application.Custody.ICustodyStore>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddScoped<NIAWMS.Application.Custody.ICustodyService,NIAWMS.Application.Custody.CustodyService>();
builder.Services.AddSingleton<NIAWMS.Application.Maintenance.IMaintenanceStore>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddScoped<NIAWMS.Application.Maintenance.IMaintenanceService,NIAWMS.Application.Maintenance.MaintenanceService>();
builder.Services.AddSingleton<NIAWMS.Application.Maintenance.IReturnFaultStore>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddScoped<NIAWMS.Application.Maintenance.IMaintenanceOperations,NIAWMS.Application.Maintenance.ReturnFaultOperations>();
builder.Services.AddSingleton<NIAWMS.Application.Reporting.IReportStore>(s=>s.GetRequiredService<SyntheticWorkspace>());
builder.Services.AddScoped<NIAWMS.Application.Reporting.IReportingQueries,NIAWMS.Application.Reporting.ReportingQueries>();
builder.Services.AddSingleton<IAssetLabelEncoder,QrLabelEncoder>();
builder.Services.AddSingleton(new AssetLinkOptions("https://localhost:7343"));
var app=builder.Build();
app.UseExceptionHandler("/preview/error");
app.Use(async(context,next)=>
{
    if(context.Connection.RemoteIpAddress is {} ip && !IPAddress.IsLoopback(ip)) { context.Response.StatusCode=403; return; }
    if(context.Request.Path.StartsWithSegments("/Account") || context.Request.Path.StartsWithSegments("/Admin"))
    { context.Response.StatusCode=404;return; }
    context.Items["SyntheticPreview"]=true;
    context.Response.Headers.ContentSecurityPolicy="default-src 'self'; style-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    context.Response.Headers.CacheControl="no-store";
    context.Response.Headers.XContentTypeOptions="nosniff";
    await next();
});
app.UseNiawmsStaticAssets(); app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
app.MapGet("/",()=>Results.Redirect("/assets")).AllowAnonymous();
app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}");
app.MapGet("/preview/error",()=>Results.Problem("Synthetic preview could not complete the request.")).AllowAnonymous();
await app.RunAsync();
}
}
