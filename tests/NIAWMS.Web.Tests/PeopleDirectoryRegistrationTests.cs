using NIAWMS.Application.Requests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using NIAWMS.Application.Import;
using NIAWMS.Application.Maintenance;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Reporting;
using NIAWMS.PreviewHost;
using NIAWMS.TestSupport;

namespace NIAWMS.Web.Tests;

public sealed class PeopleDirectoryRegistrationTests
{
    [Fact]
    public async Task ProductionAliasSharesRequestStoreWithinScopeButNotAcrossScopes()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var services = first.ServiceProvider;
        var directory = services.GetRequiredService<IPeopleDirectory>();
        Assert.Same(services.GetRequiredService<IRequestStore>(), directory);
        Assert.NotSame(directory, second.ServiceProvider.GetRequiredService<IPeopleDirectory>());
        Assert.IsType<MaintenanceService>(services.GetRequiredService<IMaintenanceService>());
        Assert.IsType<ReportingQueries>(services.GetRequiredService<IReportingQueries>());
        Assert.IsType<PilotImporter>(services.GetRequiredService<IPilotImporter>());
        // Resolution only: do not connect to SQL in an offline test.
    }

    [Fact]
    public async Task PreviewAliasSharesOnlyTheSyntheticWorkspace()
    {
        await using var factory = new WebApplicationFactory<PreviewEntryPoint>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var services = first.ServiceProvider;
        var directory = services.GetRequiredService<IPeopleDirectory>();
        Assert.Same(services.GetRequiredService<SyntheticWorkspace>(), directory);
        Assert.Same(services.GetRequiredService<IRequestStore>(), directory);
        Assert.Same(directory, second.ServiceProvider.GetRequiredService<IPeopleDirectory>());
        Assert.IsType<MaintenanceService>(services.GetRequiredService<IMaintenanceService>());
        Assert.IsType<ReportingQueries>(services.GetRequiredService<IReportingQueries>());
    }
}
