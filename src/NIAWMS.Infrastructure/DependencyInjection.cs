using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Infrastructure.Common;
using NIAWMS.Infrastructure.Common.Auditing;
using NIAWMS.Infrastructure.Common.Transactions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Identity;
using NIAWMS.Infrastructure.Identity;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNiawms(this IServiceCollection services, IConfiguration config)
    {
        var connection = config.GetConnectionString("Niawms") ?? "Server=localhost;Database=Niawms_Development;Integrated Security=true;Encrypt=true;TrustServerCertificate=false;Connect Timeout=5";
        services.AddDbContext<NiawmsDbContext>(options => options.UseSqlServer(connection));
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
        {
            options.Password.RequiredLength=14;
            options.Password.RequireDigit=false; options.Password.RequireLowercase=false;
            options.Password.RequireUppercase=false; options.Password.RequireNonAlphanumeric=false;
            options.Lockout.MaxFailedAccessAttempts=5; options.Lockout.DefaultLockoutTimeSpan=TimeSpan.FromMinutes(15);
            options.User.RequireUniqueEmail=false;
        }).AddEntityFrameworkStores<NiawmsDbContext>().AddDefaultTokenProviders();
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan=TimeSpan.FromMinutes(30));
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath="/Account/Login"; options.AccessDeniedPath="/Account/Denied";
            options.Cookie.Name="__Host-Niawms"; options.Cookie.HttpOnly=true;
            options.Cookie.SecurePolicy=Microsoft.AspNetCore.Http.CookieSecurePolicy.Always;
            options.Cookie.SameSite=Microsoft.AspNetCore.Http.SameSiteMode.Lax;
            options.ExpireTimeSpan=TimeSpan.FromMinutes(30); options.SlidingExpiration=true;
            options.Events.OnValidatePrincipal = context => context.HttpContext.RequestServices.GetRequiredService<SessionValidator>().ValidateAsync(context);
        });
        services.AddHttpContextAccessor();
        services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, PrincipalFactory>();
        services.AddScoped<SessionValidator>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<ICurrentActor,CurrentActor>();
        services.AddScoped<IUnitOfWork,UnitOfWork>();
        services.AddScoped<IAuditWriter,AuditWriter>();
        services.AddScoped<IAccountService,AccountService>();
        services.AddScoped<AdministrationService>();
        services.AddScoped<IAdministrationService>(s=>s.GetRequiredService<AdministrationService>());
        services.AddScoped<IAdminBootstrap>(s=>s.GetRequiredService<AdministrationService>());
        services.AddScoped<NIAWMS.Application.Catalog.ICatalogStore,NIAWMS.Infrastructure.Catalog.SqlCatalogStore>();
        services.AddScoped<NIAWMS.Application.Inventory.IReferenceGuard,NIAWMS.Infrastructure.Inventory.ReferenceGuard>();
        services.AddScoped<NIAWMS.Application.Inventory.IStockStore,NIAWMS.Infrastructure.Inventory.SqlStockStore>();
        services.AddScoped<NIAWMS.Application.Inventory.IStockReviewStore,NIAWMS.Infrastructure.Inventory.StockReviewStore>();
        services.AddScoped<NIAWMS.Application.Inventory.IStockReviewService,NIAWMS.Application.Inventory.StockReviewService>();
        services.AddScoped<NIAWMS.Application.Common.Transactions.IIdempotentExecutor,NIAWMS.Infrastructure.Inventory.IdempotentExecutor>();
        services.AddScoped<NIAWMS.Application.Inventory.IStockPostingService,NIAWMS.Application.Inventory.StockPostingService>();
        services.AddScoped<NIAWMS.Application.Inventory.IStockService,NIAWMS.Application.Inventory.StockService>();
        services.AddScoped<NIAWMS.Application.Catalog.ICatalogService,NIAWMS.Application.Catalog.CatalogService>();
        services.AddScoped<NIAWMS.Application.Requests.IRequestStore,NIAWMS.Infrastructure.Requests.RequestStore>();
        services.AddScoped<NIAWMS.Application.Organization.IPeopleDirectory>(s=>s.GetRequiredService<NIAWMS.Application.Requests.IRequestStore>());
        services.AddScoped<NIAWMS.Application.Requests.IRequestService,NIAWMS.Application.Requests.RequestService>();
        services.AddScoped<NIAWMS.Application.Custody.ICustodyStore,NIAWMS.Infrastructure.Custody.CustodyStore>();
        services.AddScoped<NIAWMS.Application.Custody.ICustodyService,NIAWMS.Application.Custody.CustodyService>();
        services.AddScoped<NIAWMS.Application.Maintenance.IMaintenanceStore,NIAWMS.Infrastructure.Maintenance.MaintenanceStore>();
        services.AddScoped<NIAWMS.Application.Maintenance.IMaintenanceService,NIAWMS.Application.Maintenance.MaintenanceService>();
        services.AddScoped<NIAWMS.Application.Maintenance.IReturnFaultStore,NIAWMS.Infrastructure.Maintenance.ReturnFaultStore>();
        services.AddScoped<NIAWMS.Application.Maintenance.IMaintenanceOperations,NIAWMS.Application.Maintenance.ReturnFaultOperations>();
        services.AddSingleton<NIAWMS.Application.Catalog.IAssetLabelEncoder,NIAWMS.Infrastructure.Catalog.QrLabelEncoder>();
        services.AddSingleton(new NIAWMS.Application.Catalog.AssetLinkOptions(config["App:PublicBaseUrl"] ?? "https://localhost:7243"));
        services.AddScoped<NIAWMS.Application.Reporting.IReportStore,NIAWMS.Infrastructure.Reporting.SqlReportStore>();
        services.AddScoped<NIAWMS.Application.Reporting.IReportingQueries,NIAWMS.Application.Reporting.ReportingQueries>();
        services.AddScoped<NIAWMS.Application.Import.IImportStore,NIAWMS.Infrastructure.Import.SqlImportStore>();
        services.AddScoped<NIAWMS.Application.Import.IPilotImporter,NIAWMS.Application.Import.PilotImporter>();
        services.AddScoped<NIAWMS.Application.Import.IImportPolicy,NIAWMS.Infrastructure.Import.ImportPolicy>();
        return services;
    }
}
