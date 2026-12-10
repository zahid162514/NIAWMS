using NIAWMS.Application.Common.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Integration.Tests;

// Prepared for Day09; this test never substitutes an in-memory provider for SQL.
public sealed class CatalogSqlTests
{
    [Fact] public async Task SqlCatalogConstraintsHistoryAndStaleVersionWorkAcrossContexts()
    {
        var raw=Environment.GetEnvironmentVariable("NIAWMS_TEST_CONNECTION_STRING") ?? throw new InvalidOperationException("SQL integration is deferred until a test connection is supplied.");
        var sql=new SqlConnectionStringBuilder(raw);
        if(!sql.InitialCatalog.StartsWith("Niawms_Test_",StringComparison.Ordinal) || sql.InitialCatalog.Length<20
            || !string.Equals(sql.DataSource,Environment.GetEnvironmentVariable("NIAWMS_TEST_ALLOWED_SERVER"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("An explicitly allowlisted isolated SQL target is required.");
        sql.InitialCatalog+="_Catalog";
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:Niawms",sql.ConnectionString}}).Build();
        var services=new ServiceCollection();services.AddLogging();services.AddNiawms(config);
        services.AddScoped<ICurrentActor,_WarehouseSqlFixtureActor>();
        await using var provider=services.BuildServiceProvider();
        Guid itemId,locationId,assetId;
        byte[] originalVersion;
        using(var scope=provider.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            if(await db.Database.CanConnectAsync()) throw new InvalidOperationException("Provide a fresh test target; existing databases are not reset.");
            await db.Database.MigrateAsync();
            var app=scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var category=await app.SaveMasterAsync(new(MasterKind.Category,null,"BROADCAST","Broadcast",true,null,[]));
            var warehouse=await app.SaveMasterAsync(new(MasterKind.Warehouse,null,"MAIN","Main",true,null,[]));
            locationId=await app.SaveMasterAsync(new(MasterKind.Location,null,"A","Room A",true,warehouse,[]));
            itemId=await app.SaveItemAsync(new(null,"CAMERA","Camera",category,TrackingType.Serialized,"EA",true,[]));
            assetId=await app.RegisterAssetAsync(new(itemId,"CAM-001","SYNTHETIC","Demo","Camera",locationId,AssetCondition.Good));
            Assert.Equal(assetId,await app.ResolveTagAsync(" cam-001 "));
            originalVersion=Convert.FromBase64String((await app.AssetAsync(assetId)).Version!);
            // Bypass the friendly precheck to exercise the actual unique index.
            db.Assets.Add(new Asset("cam-001",itemId,TrackingType.Serialized,null,"Demo","Duplicate",locationId,AssetCondition.Good,DateTimeOffset.UtcNow));
            await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
        }
        using(var scope=provider.CreateScope())
        {
            var app=scope.ServiceProvider.GetRequiredService<ICatalogService>();
            await app.EditAssetAsync(new(assetId,"SYNTHETIC","Updated","Camera",originalVersion));
            Assert.NotEqual(originalVersion,Convert.FromBase64String((await app.AssetAsync(assetId)).Version!));
        }
        using(var scope=provider.CreateScope())
        {
            var app=scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var error=await Assert.ThrowsAsync<RuleException>(()=>app.EditAssetAsync(new(assetId,"SYNTHETIC","Stale","Camera",originalVersion)));
            Assert.Equal("Conflict",error.Code);
            var current=await app.AssetAsync(assetId);
            await app.DeactivateAssetAsync(assetId,Convert.FromBase64String(current.Version!),"Synthetic archive");
            Assert.Contains((await app.AssetAsync(assetId)).History,x=>x.Action=="AssetArchived");
            Assert.DoesNotContain((await app.AssetsAsync(new())).Rows,x=>x.Id==assetId);
            Assert.Contains((await app.AssetsAsync(new(IncludeArchived:true))).Rows,x=>x.Id==assetId);
        }
        // Retain the isolated database for evidence; no automatic DROP/cleanup.
    }
}
public sealed class _WarehouseSqlFixtureActor:ICurrentActor
{
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default)=>Task.FromResult(new ActorContext(
        Guid.Parse("11111111-1111-1111-1111-111111111111"),Guid.Parse("22222222-2222-2222-2222-222222222222"),null,
        CatalogPermissions.ForRoles(["WarehouseOperator"]),true));
}
