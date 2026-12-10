using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Reporting;
using NIAWMS.Infrastructure.Import;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.DevelopmentData;

internal sealed partial class SeedRunner(ServiceProvider provider, SeedVault vault)
{
    private async Task As(string name, Func<IServiceProvider, Task> work)
    {
        await using var scope = provider.CreateAsyncScope();
        var account = vault.Accounts[name];
        await scope.ServiceProvider.GetRequiredService<OperatorSession>().AuthenticateAsync(account.UserName, account.Password,
            () => Task.FromResult(SeedVault.Totp(account.AuthenticatorKey)));
        await work(scope.ServiceProvider);
    }

    private async Task<Guid> Step(IServiceProvider services, string key, Func<Task<Guid>> work)
    {
        if (vault.Steps.TryGetValue(key, out var saved)) return saved;
        var result = await work();
        vault.Steps[key] = result; vault.Save();
        services.GetRequiredService<NiawmsDbContext>().ChangeTracker.Clear();
        return result;
    }

    private Guid Id(string key) => vault.Steps[key];
    private Guid Key(string key) => new(SHA256.HashData(Encoding.UTF8.GetBytes(vault.DatasetId + ":" + key)).AsSpan(0, 16));
    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Identity fixture preparation rejected: " + string.Join(",", result.Errors.Select(e => e.Code)));
    }

    internal async Task RunAsync(bool seed)
    {
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            if (!await db.Database.CanConnectAsync()) throw new InvalidOperationException("The explicit development database must already exist and be migrated.");
            if (db.Database.HasPendingModelChanges() || (await db.Database.GetPendingMigrationsAsync()).Any())
                throw new InvalidOperationException("Review/apply the existing migration chain before seeding. This tool never creates or migrates a database.");
            var marker = await db.Database.SqlQueryRaw<string>("SELECT CAST(value AS nvarchar(100)) AS [Value] FROM sys.extended_properties WHERE class=0 AND name=N'Niawms.DevelopmentDataset'").SingleOrDefaultAsync();
            if (marker is null)
            {
                if (!seed || await db.Users.AnyAsync() || await db.Departments.AnyAsync() || await db.Employees.AnyAsync()
                    || await db.Categories.AnyAsync() || await db.Warehouses.AnyAsync() || await db.CatalogItems.AnyAsync()
                    || await db.Assets.AnyAsync() || await db.StockBalances.AnyAsync() || await db.StockMovements.AnyAsync()
                    || await db.EquipmentRequests.AnyAsync() || await db.AuditEvents.AnyAsync() || await db.OperationReceipts.AnyAsync())
                    throw new InvalidOperationException("Refusing to mix synthetic data with an existing unmarked dataset. No reset/delete is performed.");
                await db.Database.ExecuteSqlInterpolatedAsync($"EXEC sys.sp_addextendedproperty @name=N'Niawms.DevelopmentDataset', @value={vault.DatasetId.ToString("D")}");
            }
            else if (marker != vault.DatasetId.ToString("D")) throw new InvalidOperationException("The database belongs to a different dataset. Refusing to change it.");
        }
        if (seed && !vault.Complete)
        {
            Console.WriteLine("Preparing synthetic identities and organization...");
            await Identities();
            Console.WriteLine("Creating catalog, bins and 240 serialized assets...");
            await Catalog();
            Console.WriteLine("Posting stock receipts, transfers, issues and independent reviews...");
            await Stock();
            Console.WriteLine("Creating request decisions, physical custody/returns and faults...");
            await Equipment();
        }
        await Verify();
        if (seed) { vault.Complete = true; vault.Save(); }
    }

    private async Task PrepareAccount(IServiceProvider services, string name, string role, Guid? employee, bool bootstrap = false)
    {
        var db = services.GetRequiredService<NiawmsDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var account = vault.Account(name);
        var user = await users.FindByNameAsync(name);
        if (user is null)
        {
            account.UserId = bootstrap
                ? await services.GetRequiredService<IAdminBootstrap>().CreateAsync(name, account.InitialPassword)
                : await services.GetRequiredService<IAdministrationService>().CreateAccountAsync(name, account.InitialPassword, [role], employee);
            vault.Save(); user = (await users.FindByIdAsync(account.UserId.ToString()))!;
        }
        if (!account.Prepared)
        {
            // Explicit fixture provisioning in this guarded non-shipping tool; real web authentication stays unchanged.
            if (!await users.CheckPasswordAsync(user, account.Password)) Require(await users.ChangePasswordAsync(user, account.InitialPassword, account.Password));
            account.AuthenticatorKey = await users.GetAuthenticatorKeyAsync(user) ?? "";
            if (account.AuthenticatorKey.Length == 0)
            {
                Require(await users.ResetAuthenticatorKeyAsync(user));
                account.AuthenticatorKey = (await users.GetAuthenticatorKeyAsync(user))!;
            }
            if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, SeedVault.Totp(account.AuthenticatorKey)))
                throw new InvalidOperationException("Fixture authenticator verification failed.");
            Require(await users.SetTwoFactorEnabledAsync(user, true));
            Require(await users.SetLockoutEnabledAsync(user, true));
            user.MustChangePassword = false; account.UserId = user.Id;
            Require(await users.UpdateAsync(user));
            await services.GetRequiredService<IUnitOfWork>().ExecuteAsync(() =>
            {
                services.GetRequiredService<IAuditWriter>().Stage(user.Id, "DevelopmentFixtureAccountPrepared", "Account", user.Id, "Synthetic local data; generated password and verified TOTP; not a pilot account.");
                return Task.FromResult(true);
            });
            account.Prepared = true; vault.Save();
        }
        db.ChangeTracker.Clear();
    }

    private async Task Verify()
    {
        await As("demo.manager", async services =>
        {
            var db = services.GetRequiredService<NiawmsDbContext>();
            var reconciliation = await services.GetRequiredService<IReportingQueries>().ReconcileAsync();
            if (!reconciliation.IsClean || await db.OperationReceipts.AnyAsync(r => r.CompletedAtUtc == null))
                throw new InvalidOperationException("Seeded database consistency check failed.");
            var counts = new Dictionary<string, int>
            {
                ["accounts"] = await db.Users.CountAsync(), ["departments"] = await db.Departments.CountAsync(),
                ["employees"] = await db.Employees.CountAsync(), ["categories"] = await db.Categories.CountAsync(),
                ["warehouses"] = await db.Warehouses.CountAsync(), ["bins"] = await db.StorageLocations.CountAsync(),
                ["catalogItems"] = await db.CatalogItems.CountAsync(), ["assets"] = await db.Assets.CountAsync(),
                ["stockBalances"] = await db.StockBalances.CountAsync(), ["stockMovements"] = await db.StockMovements.CountAsync(),
                ["requests"] = await db.EquipmentRequests.CountAsync(), ["custodies"] = await db.AssetCustodies.CountAsync(),
                ["openCustodies"] = await db.AssetCustodies.CountAsync(c => c.ClosedAtUtc == null), ["returns"] = await db.ReturnRecords.CountAsync(),
                ["faults"] = await db.MaintenanceTickets.CountAsync(), ["counts"] = await db.InventoryCounts.CountAsync(),
                ["adjustments"] = await db.AdjustmentProposals.CountAsync(), ["auditEvents"] = await db.AuditEvents.CountAsync(),
                ["operationReceipts"] = await db.OperationReceipts.CountAsync()
            };
            if (counts["assets"] < 240 || counts["employees"] < 48 || counts["requests"] < 84 || counts["returns"] < 12)
                throw new InvalidOperationException("Dataset is incomplete; rerun the guarded seed operation to finish its recorded steps.");
            var summary = new { dataset = "SYNTHETIC LOCAL DEVELOPMENT", datasetId = vault.DatasetId, verifiedAtUtc = DateTimeOffset.UtcNow,
                database = "Niawms_Development", counts, reconciliation, requestStates = await db.EquipmentRequests.GroupBy(r => r.State).Select(g => new { state = g.Key.ToString(), count = g.Count() }).ToArrayAsync() };
            Directory.CreateDirectory("artifacts/quality");
            await File.WriteAllTextAsync("artifacts/quality/development-data.json", JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine(JsonSerializer.Serialize(new { counts, reconciliation.IsClean }));
        });
    }
}
