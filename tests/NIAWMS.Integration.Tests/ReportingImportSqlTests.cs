using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Import;
using NIAWMS.Application.Inventory;
using NIAWMS.Application.Reporting;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Persistence;
using NIAWMS.Infrastructure.Import;
namespace NIAWMS.Integration.Tests;
// Prepared, not executed in B08. No provider substitutes or database deletion.
public sealed class ReportingImportSqlTests
{
    [Fact]public async Task INT13_INT14_ReportScope_Reconciliation_ImportTransactionsResumeAndGlobalSourceKeys()
    {
        var sql=new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("NIAWMS_TEST_CONNECTION_STRING")??throw new InvalidOperationException("Supply an isolated SQL test connection on Day09."));
        if(!sql.InitialCatalog.StartsWith("Niawms_Test_",StringComparison.Ordinal)||sql.InitialCatalog.Length<20||!string.Equals(sql.DataSource,Environment.GetEnvironmentVariable("NIAWMS_TEST_ALLOWED_SERVER"),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Exact allowlisted isolated SQL target required.");
        sql.InitialCatalog+="_ReportingImport";var fault=new ImportSqlFault();var services=new ServiceCollection();services.AddLogging();
        var configuration=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:Niawms",sql.ConnectionString},{"Imports:Enabled","true"},{"Operations:MaintenanceMode","true"}}).Build();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddNiawms(configuration);
        services.AddDbContext<NiawmsDbContext>(o=>o.UseSqlServer(sql.ConnectionString).AddInterceptors(fault));services.AddScoped<Day08SqlActor>();services.AddScoped<ICurrentActor>(s=>s.GetRequiredService<Day08SqlActor>());services.AddScoped<OperatorSession>();
        await using var provider=services.BuildServiceProvider();Guid asset,item,bin;
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();if(await db.Database.CanConnectAsync())throw new InvalidOperationException("Existing databases are never reset. Supply a fresh test target.");await db.Database.MigrateAsync();
            db.Departments.AddRange(new Department{Id=Day08SqlActor.Department,Code="SYNTH",Name="Synthetic department"},new Department{Id=Day08SqlActor.OtherDepartment,Code="OTHER",Name="Synthetic other department"});
            foreach(var role in Day08SqlActor.Names)
            {db.Users.Add(new(){Id=Day08SqlActor.User(role),UserName="synthetic-"+role,NormalizedUserName=("synthetic-"+role).ToUpperInvariant(),MustChangePassword=false});db.Employees.Add(new(){Id=Day08SqlActor.Person(role),UserId=Day08SqlActor.User(role),EmployeeCode="SYNTH-"+role,DisplayName="Synthetic "+role,DepartmentId=Day08SqlActor.Department});}
            var category=new Category("EQUIPMENT","Synthetic equipment",DateTimeOffset.UtcNow);var warehouse=new Warehouse("MAIN","Main",DateTimeOffset.UtcNow);var location=new StorageLocation(warehouse.Id,"A","A",DateTimeOffset.UtcNow);bin=location.Id;
            var serialized=new CatalogItem("CAMERA","Camera",category.Id,TrackingType.Serialized,"EA",DateTimeOffset.UtcNow);var quantity=new CatalogItem("HDMI","Cable",category.Id,TrackingType.Quantity,"EA",DateTimeOffset.UtcNow);item=quantity.Id;
            var camera=new Asset("SYNTH-CAM",serialized.Id,TrackingType.Serialized,"SYNTHETIC","Fixture","Camera",bin,AssetCondition.Good,DateTimeOffset.UtcNow);asset=camera.Id;db.AddRange(category,warehouse,location,serialized,quantity,camera);await db.SaveChangesAsync();
        }
        async Task<T> Run<T>(string role,Func<IServiceProvider,Task<T>> work){await using var scope=provider.CreateAsyncScope();scope.ServiceProvider.GetRequiredService<Day08SqlActor>().Name=role;return await work(scope.ServiceProvider);}
        // Actual Identity password, authenticator, lockout counter and current actor across awaited console calls.
        await Run("WarehouseOperator",async s=>
        {
            var users=s.GetRequiredService<UserManager<ApplicationUser>>();var roles=s.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var user=(await users.FindByIdAsync(Day08SqlActor.User("WarehouseOperator").ToString()))!;
            Assert.True((await users.AddPasswordAsync(user,"Synthetic only test passphrase 2026")).Succeeded);
            Assert.True((await users.SetLockoutEnabledAsync(user,true)).Succeeded);Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);Assert.True((await users.SetTwoFactorEnabledAsync(user,true)).Succeeded);
            Assert.True((await roles.CreateAsync(new IdentityRole<Guid>("WarehouseOperator"))).Succeeded);Assert.True((await users.AddToRoleAsync(user,"WarehouseOperator")).Succeeded);
            var session=s.GetRequiredService<OperatorSession>();
            await Assert.ThrowsAsync<RuleException>(()=>session.AuthenticateAsync(user.UserName!,"wrong synthetic password",()=>Task.FromResult("000000")));Assert.Equal(1,await users.GetAccessFailedCountAsync(user));
            var key=(await users.GetAuthenticatorKeyAsync(user))!;
            await session.AuthenticateAsync(user.UserName!,"Synthetic only test passphrase 2026",()=>Task.FromResult(Totp(key)));
            var actor=await session.RequireAsync();Assert.Equal(user.Id,actor.UserId);Assert.True(actor.MfaSatisfied);Assert.Contains(StockPermissions.Post,actor.Permissions);Assert.Equal(0,await users.GetAccessFailedCountAsync(user));
            user.AuthorizationVersion++;await users.UpdateAsync(user);Assert.Equal("OperatorSessionExpired",(await Assert.ThrowsAsync<RuleException>(()=>session.RequireAsync())).Code);return true;
        });
        var date=DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(6)).DateTime);
        var bytes=Encoding.UTF8.GetBytes("SourceKey,ItemCode,LocationCode,Quantity,Reference\none,HDMI,A,10,SYNTHETIC-ONE\ntwo,HDMI,A,20,SYNTHETIC-TWO\n");
        Task<ImportSummary> Apply(string source="PILOT",string role="WarehouseOperator",byte[]? data=null)=>Run(role,s=>s.GetRequiredService<IPilotImporter>().ApplyAsync(data??bytes,source,ImportType.OpeningStock,date));
        await Run("WarehouseOperator",async s=>{Assert.True((await s.GetRequiredService<IPilotImporter>().DryRunAsync(bytes,"PILOT",ImportType.OpeningStock,date)).Valid);var db=s.GetRequiredService<NiawmsDbContext>();Assert.Empty(await db.ImportBatches.ToArrayAsync());Assert.Empty(await db.StockBalances.ToArrayAsync());return true;});
        // Row one commits, actual SQL writes for row two fail before commit, including its marker and receipt.
        fault.Key="TWO";await Assert.ThrowsAsync<IOException>(()=>Apply());fault.Key=null;
        await Run("WarehouseManager",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();Assert.Single(await db.ImportRows.ToArrayAsync());Assert.Single(await db.StockMovements.ToArrayAsync());Assert.Single(await db.OperationReceipts.ToArrayAsync());Assert.Equal(10,await db.StockBalances.Select(b=>b.Quantity).SingleAsync());return true;});
        var batchVersion=await Run("WarehouseManager",s=>s.GetRequiredService<NiawmsDbContext>().ImportBatches.Select(b=>b.RowVersion).SingleAsync());Assert.Equal(8,batchVersion.Length);
        var resumed=await Apply();Assert.Equal(1,resumed.NewlyApplied);Assert.Equal(1,resumed.Replayed);Assert.Equal(2,await Run("WarehouseManager",s=>s.GetRequiredService<NiawmsDbContext>().ImportRows.CountAsync()));
        Assert.NotEqual(batchVersion,await Run("WarehouseManager",s=>s.GetRequiredService<NiawmsDbContext>().ImportBatches.Select(b=>b.RowVersion).SingleAsync()));
        var replay=await Apply(role:"WarehouseManager");Assert.Equal(2,replay.Replayed);Assert.Equal(0,replay.NewlyApplied);
        var changed=Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace(",10,",",11,",StringComparison.Ordinal));await Assert.ThrowsAsync<RuleException>(()=>Apply(role:"WarehouseManager",data:changed));
        // Different actors/batches contend for the same durable source key; conflicts are explicit, replay is safe.
        var raceBytes=Encoding.UTF8.GetBytes("SourceKey,ItemCode,LocationCode,Quantity,Reference\nrace,HDMI,A,1,SYNTHETIC-RACE\n");var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<ImportSummary?> Race(string role){await start.Task;try{return await Apply("RACE",role,raceBytes);}catch(RuleException e)when(e.Code=="Conflict"){return null;}}
        var r1=Task.Run(()=>Race("WarehouseOperator"));var r2=Task.Run(()=>Race("WarehouseManager"));start.SetResult();await Task.WhenAll(r1,r2);await Apply("RACE","WarehouseManager",raceBytes);
        await Run("WarehouseManager",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();Assert.Equal(31,await db.StockBalances.Where(b=>b.CatalogItemId==item&&b.StorageLocationId==bin).Select(b=>b.Quantity).SingleAsync());Assert.Single(await db.ImportRows.Where(r=>r.SourceSystem=="RACE").ToArrayAsync());return true;});
        var assetBytes=Encoding.UTF8.GetBytes("SourceKey,ItemCode,AssetTag,SerialNumber,Make,Model,LocationCode,Condition\nnew,CAMERA,SYNTH-NEW,SYNTHETIC-NEW,Fixture,Camera,A,Good\n");
        await Run("WarehouseOperator",s=>s.GetRequiredService<IPilotImporter>().ApplyAsync(assetBytes,"PILOT",ImportType.Assets,null));
        Assert.Equal(1,(await Run("WarehouseManager",s=>s.GetRequiredService<IPilotImporter>().ApplyAsync(assetBytes,"PILOT",ImportType.Assets,null))).Replayed);
        // Real scoped projections, private drafts, and frozen custody department after a personnel move.
        var custody=await Run("WarehouseOperator",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();var now=DateTimeOffset.UtcNow;var r=new EquipmentRequest(Day08SqlActor.Person("Employee"),asset,"Synthetic reporting",now.AddDays(-1),now.AddDays(1),now);r.Submit(Day08SqlActor.Department,now);r.Decide(true,now);db.EquipmentRequests.Add(r);await db.SaveChangesAsync();var a=await db.Assets.AsNoTracking().SingleAsync(a=>a.Id==asset);return await s.GetRequiredService<ICustodyService>().CheckoutAsync(new(r.Id,asset,AssetCondition.Good,r.RowVersion,a.RowVersion,Guid.NewGuid()));});
        await Run("WarehouseManager",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();var employee=await db.Employees.SingleAsync(e=>e.Id==Day08SqlActor.Person("Employee"));employee.DepartmentId=Day08SqlActor.OtherDepartment;
            db.EquipmentRequests.Add(new(Day08SqlActor.Person("WarehouseOperator"),asset,"Synthetic private draft",DateTimeOffset.UtcNow,DateTimeOffset.UtcNow.AddDays(1),DateTimeOffset.UtcNow));await db.SaveChangesAsync();return true;});
        foreach(var role in new[]{"DepartmentManager","Employee","Auditor"})Assert.Equal(custody.Id,(await Run(role,s=>s.GetRequiredService<IReportingQueries>().ReadAsync(new(ReportKind.Assignments,ReportView.Open)))).Data.Rows.Single().Id);
        Assert.Single((await Run("Auditor",s=>s.GetRequiredService<IReportingQueries>().ReadAsync(new(ReportKind.Requests)))).Data.Rows);
        var checkpoint=await Run("Auditor",s=>s.GetRequiredService<IReportingQueries>().ReconcileAsync());Assert.True(checkpoint.IsClean);
        // Ledger-only pair must be reported; never auto-create its missing balance.
        await Run("WarehouseManager",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.StockBalances WHERE CatalogItemId={item} AND StorageLocationId={bin}");return true;});
        Assert.Equal(1,(await Run("Auditor",s=>s.GetRequiredService<IReportingQueries>().ReconcileAsync())).BalanceMismatches);
        await Run("WarehouseManager",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();var permissions=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"runtime-permissions.sql"));await db.Database.ExecuteSqlRawAsync(permissions.Replace("$(TargetDatabase)",sql.InitialCatalog.Replace("'","''"),StringComparison.Ordinal));await db.Database.ExecuteSqlRawAsync("CREATE USER niawms_import_fixture WITHOUT LOGIN; ALTER ROLE niawms_runtime ADD MEMBER niawms_import_fixture;");await db.Database.OpenConnectionAsync();
            try{await db.Database.ExecuteSqlRawAsync("EXECUTE AS USER=N'niawms_import_fixture';");Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.ImportRows',N'OBJECT',N'UPDATE') AS [Value]").SingleAsync());Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.ImportRows',N'OBJECT',N'DELETE') AS [Value]").SingleAsync());}finally{await db.Database.ExecuteSqlRawAsync("REVERT;");await db.Database.CloseConnectionAsync();}return true;});
        // Keep this isolated evidence database. Do not reset or drop it.
    }
    private static string Totp(string key)
    {
        const string alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";var decoded=new List<byte>();var bits=0;var buffer=0;
        foreach(var c in key.TrimEnd('=')){buffer=(buffer<<5)|alphabet.IndexOf(c);bits+=5;if(bits>=8){bits-=8;decoded.Add((byte)(buffer>>bits));}}
        var counter=BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30);if(BitConverter.IsLittleEndian)Array.Reverse(counter);
        var hash=HMACSHA1.HashData(decoded.ToArray(),counter);var offset=hash[^1]&15;var binary=((hash[offset]&127)<<24)|(hash[offset+1]<<16)|(hash[offset+2]<<8)|hash[offset+3];return (binary%1000000).ToString("D6",System.Globalization.CultureInfo.InvariantCulture);
    }
}
public sealed class Day08SqlActor:ICurrentActor
{
    public static readonly string[] Names=["WarehouseOperator","WarehouseManager","DepartmentManager","Employee","Auditor"];
    public static readonly Guid Department=Guid.Parse("18181818-1818-1818-1818-181818181818"),OtherDepartment=Guid.Parse("28282828-2828-2828-2828-282828282828");
    public string Name {get;set;}="WarehouseOperator";
    public static Guid User(string role)=>Guid.Parse($"00000000-0000-0000-0000-{1100+Array.IndexOf(Names,role):D12}");
    public static Guid Person(string role)=>Guid.Parse($"00000000-0000-0000-0000-{1200+Array.IndexOf(Names,role):D12}");
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default){var p=CatalogPermissions.ForRoles([Name]);p.UnionWith(StockPermissions.ForRoles([Name]));p.UnionWith(RequestPermissions.ForRoles([Name]));p.UnionWith(CustodyPermissions.ForRoles([Name]));p.UnionWith(ReportPermissions.ForRoles([Name]));return Task.FromResult(new ActorContext(User(Name),Person(Name),Department,p,true));}
}
public sealed class ImportSqlFault:SaveChangesInterceptor
{
    public string? Key {get;set;}
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data,int result,CancellationToken cancellationToken=default)
    {if(Key is not null&&data.Context!.ChangeTracker.Entries<ImportRow>().Any(e=>e.Entity.SourceKey==Key))throw new IOException("Synthetic failure after SQL provenance/business save before commit");return base.SavedChangesAsync(data,result,cancellationToken);}
}
