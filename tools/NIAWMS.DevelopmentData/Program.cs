using System.Runtime.Versioning;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Import;
using NIAWMS.DevelopmentData;

[assembly: SupportedOSPlatform("windows")]

try
{
    if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("This local tool requires Windows DPAPI.");
    if (args.Length == 2 && args[0] == "--show-account")
    {
        SeedVault.ShowAccount(args[1]);
        return 0;
    }
    if (args.Length != 5 || args[0] is not ("--seed" or "--verify") || args[1] != "--server" || args[3] != "--database")
        throw new InvalidOperationException("Use --seed|--verify --server '.\\SQLEXPRESS' --database Niawms_Development, or --show-account demo.manager in a private terminal.");
    var server = args[2];
    var database = args[4];
    LocalSeedGuard.RequireTarget(server, database);
    using var seedLock = SeedVault.AcquireLock();
    var connection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
    {
        DataSource = server, InitialCatalog = database, IntegratedSecurity = true,
        Encrypt = true, TrustServerCertificate = true, ConnectTimeout = 10,
        ApplicationName = "NIAWMS Local Synthetic Data"
    };
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:Niawms"] = connection.ConnectionString,
        ["App:PublicBaseUrl"] = "https://localhost:7243"
    }).Build();
    var services = new ServiceCollection();
    services.AddLogging(options => options.SetMinimumLevel(LogLevel.Warning));
    services.AddSingleton<IConfiguration>(configuration);
    services.AddNiawms(configuration);
    // Actual password/TOTP validation and CurrentActor; no synthetic authentication adapter.
    services.AddScoped<OperatorSession>();
    services.AddScoped<ICurrentActor>(s => s.GetRequiredService<OperatorSession>());
    await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    var runner = new SeedRunner(provider, SeedVault.LoadOrCreate(args[0] == "--seed"));
    await runner.RunAsync(args[0] == "--seed");
    return 0;
}
catch (Exception error)
{
    // Identity/database exceptions can include sensitive details. Store no credentials in logs.
    Console.Error.WriteLine($"Development data failed ({error.GetType().Name}): {error.Message}");
    return 1;
}
