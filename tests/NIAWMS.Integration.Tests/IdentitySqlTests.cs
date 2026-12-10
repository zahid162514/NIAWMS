using NIAWMS.Application.Common.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Identity;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Integration.Tests;
public sealed class IdentitySqlTests
{
    [Fact] public async Task MigrationsBootstrapAndAppendOnlyAuditWorkOnSqlServer()
    {
        var connection=Environment.GetEnvironmentVariable("NIAWMS_TEST_CONNECTION_STRING") ?? throw new InvalidOperationException("SQL integration tests require NIAWMS_TEST_CONNECTION_STRING; missing SQL is not a passing test.");
        var sql=new SqlConnectionStringBuilder(connection);
        if (!sql.InitialCatalog.StartsWith("Niawms_Test_",StringComparison.Ordinal) || sql.InitialCatalog.Length<20)
            throw new InvalidOperationException("Only explicitly named Niawms_Test_* databases are allowed.");
        var allowed=Environment.GetEnvironmentVariable("NIAWMS_TEST_ALLOWED_SERVER");
        if (string.IsNullOrWhiteSpace(allowed) || !string.Equals(sql.DataSource,allowed,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Server must match NIAWMS_TEST_ALLOWED_SERVER exactly.");
        var services=new ServiceCollection(); services.AddLogging();
        services.AddNiawms(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:Niawms",connection}}).Build());
        var auditFault=new AuditFailure();
        var actorId=Guid.Empty;
        services.AddDbContext<NiawmsDbContext>(options=>options.AddInterceptors(auditFault));
        services.AddScoped<ICurrentActor>(_=>new VerifiedTestAdministrator(()=>actorId));
        using var provider=services.BuildServiceProvider(); using var scope=provider.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
        if (await db.Database.CanConnectAsync()) throw new InvalidOperationException("Provide a fresh, non-existing test database; existing databases are never reset.");
        await db.Database.MigrateAsync();
        var bootstrap=scope.ServiceProvider.GetRequiredService<IAdminBootstrap>();
        var admin=await bootstrap.CreateAsync("synthetic-admin",Guid.NewGuid()+"-FixtureOnly");
        actorId=admin;
        Assert.Equal(6,await db.Roles.CountAsync()); Assert.Equal(1,await db.Users.CountAsync());
        Assert.Contains(await db.AuditEvents.ToListAsync(),x=>x.ActorId==admin && x.Action=="AdministratorBootstrapped");
        await Assert.ThrowsAsync<NIAWMS.Domain.Organization.RuleException>(()=>bootstrap.CreateAsync("second-admin",Guid.NewGuid()+"-FixtureOnly"));
        var audit=await db.AuditEvents.FirstAsync(); audit.Action="tampered";
        await Assert.ThrowsAsync<NIAWMS.Domain.Organization.RuleException>(()=>db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        var administration=scope.ServiceProvider.GetRequiredService<IAdministrationService>();
        auditFault.Enabled=true;
        await Assert.ThrowsAsync<IOException>(()=>administration.CreateAccountAsync("rollback-fixture",Guid.NewGuid()+"-FixtureOnly",[Roles.Administrator],null));
        auditFault.Enabled=false;
        Assert.Equal(1,await db.Users.CountAsync());
        Assert.False(await db.AuditEvents.AnyAsync(x=>x.Action=="AccountCreated"));
        await Assert.ThrowsAsync<NIAWMS.Domain.Organization.RuleException>(()=>administration.ChangeAccessAsync(admin,false,[Roles.Administrator],"Fixture last admin check"));
        var token=await administration.IssueResetAsync(admin,"Fixture reset replay test");
        var accounts=scope.ServiceProvider.GetRequiredService<IAccountService>();
        await accounts.ResetPasswordAsync("synthetic-admin",token,Guid.NewGuid()+"-ChangedFixture");
        await Assert.ThrowsAsync<NIAWMS.Domain.Organization.RuleException>(()=>accounts.ResetPasswordAsync("synthetic-admin",token,Guid.NewGuid()+"-ReplayedFixture"));
        // Deliberately retain this named isolated database as evidence. Never drop unknown/existing databases.
    }
}

internal sealed class VerifiedTestAdministrator(Func<Guid> id) : ICurrentActor
{
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default) => Task.FromResult(new ActorContext(id(),null,null,new HashSet<string>{"Accounts.Manage"},true));
}
internal sealed class AuditFailure : SaveChangesInterceptor
{
    public bool Enabled { get; set; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken cancellationToken=default)
    {
        if (Enabled && data.Context!.ChangeTracker.Entries<NIAWMS.Domain.Organization.AuditEvent>().Any(x=>x.State==EntityState.Added))
            throw new IOException("Injected audit failure");
        return ValueTask.FromResult(result);
    }
}
