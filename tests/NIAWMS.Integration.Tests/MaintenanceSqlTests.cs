using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Integration.Tests;
// Prepared for Day09 only. These gates require an actual allowlisted isolated SQL Server target.
public sealed class MaintenanceSqlTests
{
    [Fact]public async Task INT12_FaultCheckoutAndClearanceRaces_PreserveCustody_InspectionAndAtomicHistory()
    {
        var sql=new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("NIAWMS_TEST_CONNECTION_STRING")??throw new InvalidOperationException("SQL integration is deferred until an isolated connection is supplied."));
        if(!sql.InitialCatalog.StartsWith("Niawms_Test_",StringComparison.Ordinal)||sql.InitialCatalog.Length<20||!string.Equals(sql.DataSource,Environment.GetEnvironmentVariable("NIAWMS_TEST_ALLOWED_SERVER"),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("An exact allowlisted isolated SQL target is required.");
        sql.InitialCatalog+="_Maintenance";var fault=new MaintenanceSqlFault();var clock=new CustodySqlClock(DateTimeOffset.UtcNow);var services=new ServiceCollection();services.AddLogging();
        services.AddNiawms(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:Niawms",sql.ConnectionString}}).Build());services.AddDbContext<NiawmsDbContext>(o=>o.UseSqlServer(sql.ConnectionString).AddInterceptors(fault));services.AddSingleton<IClock>(clock);services.AddScoped<MaintenanceSqlActor>();services.AddScoped<ICurrentActor>(s=>s.GetRequiredService<MaintenanceSqlActor>());
        await using var provider=services.BuildServiceProvider();Guid asset,bin;
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();if(await db.Database.CanConnectAsync())throw new InvalidOperationException("Existing targets are never reset; supply a fresh database.");await db.Database.MigrateAsync();
            db.Departments.Add(new(){Id=MaintenanceSqlActor.Department,Code="SYNTH",Name="Synthetic department"});
            foreach(var name in new[]{"Operator","Manager","Employee"}){db.Users.Add(new(){Id=MaintenanceSqlActor.User(name),UserName="synthetic-"+name,NormalizedUserName=("synthetic-"+name).ToUpperInvariant(),MustChangePassword=false});db.Employees.Add(new(){Id=MaintenanceSqlActor.Person(name),UserId=MaintenanceSqlActor.User(name),EmployeeCode="SYNTH-"+name,DisplayName="Synthetic "+name,DepartmentId=MaintenanceSqlActor.Department});}
            var c=new Category("EQUIP","Synthetic equipment",clock.UtcNow);var w=new Warehouse("MAIN","Main",clock.UtcNow);var l=new StorageLocation(w.Id,"A","A",clock.UtcNow);bin=l.Id;var i=new CatalogItem("CAM","Camera",c.Id,TrackingType.Serialized,"EA",clock.UtcNow);var a=new Asset("SYNTH-CAM",i.Id,TrackingType.Serialized,"SYNTHETIC","Fixture","Camera",l.Id,AssetCondition.Good,clock.UtcNow);asset=a.Id;db.AddRange(c,w,l,i,a);await db.SaveChangesAsync();
        }
        async Task<T> Run<T>(string name,Func<IServiceProvider,Task<T>> work){await using var scope=provider.CreateAsyncScope();scope.ServiceProvider.GetRequiredService<MaintenanceSqlActor>().Name=name;return await work(scope.ServiceProvider);}
        Task<Asset> ReadAsset()=>Run("Operator",s=>s.GetRequiredService<NiawmsDbContext>().Assets.AsNoTracking().SingleAsync(a=>a.Id==asset));
        Task<MaintenanceTicket> Ticket(Guid id)=>Run("Operator",s=>s.GetRequiredService<NiawmsDbContext>().MaintenanceTickets.AsNoTracking().SingleAsync(t=>t.Id==id));
        async Task<ReportFaultCommand> ReportCommand()=>new(asset,"Synthetic fault",(await ReadAsset()).RowVersion,Guid.NewGuid());
        Task<OperationResult> Report(ReportFaultCommand c)=>Run("Operator",s=>s.GetRequiredService<IMaintenanceService>().ReportAsync(c));
        async Task<FaultWorkCommand> Work(Guid id,InspectionOutcome? outcome=null)=>new(id,"Synthetic maintenance evidence",outcome,(await Ticket(id)).RowVersion,(await ReadAsset()).RowVersion,Guid.NewGuid());
        async Task Close(Guid id){await Run("Operator",async s=>await s.GetRequiredService<IMaintenanceService>().InspectAsync(await Work(id,InspectionOutcome.Passed)));await Run("Manager",async s=>await s.GetRequiredService<IMaintenanceService>().CloseAsync(await Work(id)));}
        async Task<AssetServiceCommand> ClearCommand()=>new(asset,"Synthetic service clearance",(await ReadAsset()).RowVersion,Guid.NewGuid(),InspectionOutcome.Passed,AssetCondition.Good);
        // Rollback after actual SQL state/action/audit/receipt writes, before commit; retry preserves one result.
        var command=await ReportCommand();var original=await ReadAsset();fault.Enabled=true;await Assert.ThrowsAsync<IOException>(()=>Report(command));fault.Enabled=false;
        Assert.Equal(original.RowVersion,(await ReadAsset()).RowVersion);await Run("Operator",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();Assert.Empty(await db.MaintenanceTickets.ToArrayAsync());Assert.Empty(await db.ServiceActions.ToArrayAsync());Assert.Empty(await db.AuditEvents.ToArrayAsync());Assert.Empty(await db.OperationReceipts.ToArrayAsync());return true;});
        var initial=await Report(command);Assert.Equal(initial,await Report(command));var after=await ReadAsset();Assert.NotEqual(original.RowVersion,after.RowVersion);Assert.Equal(original.UpdatedAtUtc,after.UpdatedAtUtc);await Close(initial.Id);await Run("Manager",async s=>await s.GetRequiredService<IMaintenanceService>().ClearAsync(await ClearCommand()));
        // Create a real approved request for checkout/fault contention.
        var request=await Run("Operator",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();var r=new EquipmentRequest(MaintenanceSqlActor.Person("Employee"),asset,"Synthetic approved use",clock.UtcNow.AddHours(-1),clock.UtcNow.AddDays(1),clock.UtcNow);r.Submit(MaintenanceSqlActor.Department,clock.UtcNow);r.Decide(true,clock.UtcNow);db.EquipmentRequests.Add(r);await db.SaveChangesAsync();return r;});
        var version=(await ReadAsset()).RowVersion;var checkout=new CheckoutAssetCommand(request.Id,asset,AssetCondition.Good,request.RowVersion,version,Guid.NewGuid());var report=new ReportFaultCommand(asset,"Synthetic competing fault",version,Guid.NewGuid());var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<OperationResult?> Attempt(Func<Task<OperationResult>> work){await start.Task;try{return await work();}catch(RuleException e)when(e.Code is "Conflict" or "AssetNotEligible" or "AssetHasOpenFault"){return null;}}
        var issue=Task.Run(()=>Attempt(()=>Run("Operator",s=>s.GetRequiredService<ICustodyService>().CheckoutAsync(checkout))));var reported=Task.Run(()=>Attempt(()=>Report(report)));start.SetResult();var outcomes=await Task.WhenAll(issue,reported);Assert.Single(outcomes,r=>r is not null);
        var held=outcomes[1]??await Report(await ReportCommand());Assert.Equal(ServiceStatus.UnderMaintenance,(await ReadAsset()).ServiceStatus);
        if(outcomes[0] is {} issued)
        {
            var data=await Run("Operator",s=>s.GetRequiredService<ICustodyService>().DetailsAsync(issued.Id));Assert.Null(data.Custody.ClosedAtUtc);Assert.Equal(MaintenanceSqlActor.Person("Employee"),data.Custody.EmployeeId);
            Assert.Contains((await Run("Employee",s=>s.GetRequiredService<IMaintenanceService>().ListAsync(new()))).Rows,t=>t.Id==held.Id);
            await Assert.ThrowsAsync<RuleException>(async()=>await Run("Manager",async s=>await s.GetRequiredService<IMaintenanceService>().ClearAsync(await ClearCommand())));
            await Run("Operator",s=>s.GetRequiredService<ICustodyService>().ReturnAsync(new(issued.Id,asset,bin,AssetCondition.Good,"",InspectionOutcome.Passed,"Synthetic healthy receipt",true,data.Custody.RowVersion,data.AssetVersion,data.RequestVersion,Guid.NewGuid())));
        }
        else Assert.Equal(RequestState.Approved,await Run("Operator",s=>s.GetRequiredService<NiawmsDbContext>().EquipmentRequests.Where(r=>r.Id==request.Id).Select(r=>r.State).SingleAsync()));
        // Two faults: closure of one never clears the other; failed inspection cannot close a fault.
        var other=await Report(await ReportCommand());await Run("Operator",async s=>await s.GetRequiredService<IMaintenanceService>().InspectAsync(await Work(other.Id,InspectionOutcome.Failed)));
        await Assert.ThrowsAsync<RuleException>(async()=>await Run("Manager",async s=>await s.GetRequiredService<IMaintenanceService>().CloseAsync(await Work(other.Id))));await Close(held.Id);
        await Assert.ThrowsAsync<RuleException>(async()=>await Run("Manager",async s=>await s.GetRequiredService<IMaintenanceService>().ClearAsync(await ClearCommand())));await Close(other.Id);
        // Clearance versus newly reported fault, same expected asset version. A retried report after a winning clearance must hold it again.
        var clear=await ClearCommand();var newFault=new ReportFaultCommand(asset,"Synthetic during clearance",clear.AssetVersion,Guid.NewGuid());var race=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<OperationResult?> Race(Func<Task<OperationResult>> work){await race.Task;try{return await work();}catch(RuleException e)when(e.Code is "Conflict" or "AssetNotReadyForService"){return null;}}
        var c1=Task.Run(()=>Race(()=>Run("Manager",s=>s.GetRequiredService<IMaintenanceService>().ClearAsync(clear))));var f1=Task.Run(()=>Race(()=>Report(newFault)));race.SetResult();var winners=await Task.WhenAll(c1,f1);Assert.Single(winners,r=>r is not null);var last=winners[1]??await Report(await ReportCommand());Assert.Equal(ServiceStatus.UnderMaintenance,(await ReadAsset()).ServiceStatus);
        // Null-safe CHECKs and identity anchors reject forged service/closure rows under the migration identity.
        await Run("Operator",async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();var missing=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.ServiceActions (Id,TicketId,ActorUserId,AtUtc,Kind,Notes) VALUES ({Guid.NewGuid()},{last.Id},{MaintenanceSqlActor.User("Operator")},{clock.UtcNow},N'Inspection',N'forged null outcome')"));Assert.Equal(547,missing.Number);
            var closure=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.MaintenanceTickets SET State=N'Closed',ClosedByUserId={MaintenanceSqlActor.User("Manager")},ClosedAtUtc={clock.UtcNow} WHERE Id={last.Id}"));Assert.Equal(547,closure.Number);return true;
        });
        await Close(last.Id);await Run("Manager",async s=>await s.GetRequiredService<IMaintenanceService>().ClearAsync(await ClearCommand()));
        // Runtime permissions keep append-only actions immutable while permitting the real service workflow.
        await Run("Manager",async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();var permissions=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"runtime-permissions.sql"));await db.Database.ExecuteSqlRawAsync(permissions.Replace("$(TargetDatabase)",sql.InitialCatalog.Replace("'","''"),StringComparison.Ordinal));await db.Database.ExecuteSqlRawAsync("CREATE USER niawms_maintenance_fixture WITHOUT LOGIN; ALTER ROLE niawms_runtime ADD MEMBER niawms_maintenance_fixture;");await db.Database.OpenConnectionAsync();
            try{await db.Database.ExecuteSqlRawAsync("EXECUTE AS USER=N'niawms_maintenance_fixture';");Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.ServiceActions',N'OBJECT',N'UPDATE') AS [Value]").SingleAsync());var app=s.GetRequiredService<IMaintenanceService>();var a=await db.Assets.AsNoTracking().SingleAsync(a=>a.Id==asset);await app.UnavailableAsync(new(asset,"Synthetic manager hold",a.RowVersion,Guid.NewGuid()));a=await db.Assets.AsNoTracking().SingleAsync(a=>a.Id==asset);await app.ClearAsync(new(asset,"Synthetic verified clearance",a.RowVersion,Guid.NewGuid(),InspectionOutcome.Passed,AssetCondition.Good));}
            finally{await db.Database.ExecuteSqlRawAsync("REVERT;");await db.Database.CloseConnectionAsync();}return true;
        });
        await Run("Operator",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();Assert.False(await db.OperationReceipts.AnyAsync(r=>r.CompletedAtUtc==null));Assert.False(await db.MaintenanceTickets.AnyAsync(t=>t.State!=TicketState.Closed));return true;});
        // Retain the explicitly allowlisted isolated database; never reset/drop an unknown database.
    }
}
public sealed class MaintenanceSqlActor:ICurrentActor
{
    public static readonly Guid Department=Guid.Parse("16161616-1616-1616-1616-161616161616");public string Name {get;set;}="Operator";
    private static int Index(string name)=>name=="Operator"?1:name=="Manager"?2:3;
    public static Guid User(string n)=>Guid.Parse($"00000000-0000-0000-0000-{900+Index(n):D12}");public static Guid Person(string n)=>Guid.Parse($"00000000-0000-0000-0000-{950+Index(n):D12}");
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default){var role=Name=="Operator"?"WarehouseOperator":Name=="Manager"?"WarehouseManager":"Employee";var p=MaintenancePermissions.ForRoles([role]);p.UnionWith(CatalogPermissions.ForRoles([role]));p.UnionWith(CustodyPermissions.ForRoles([role]));p.UnionWith(RequestPermissions.ForRoles([role]));return Task.FromResult(new ActorContext(User(Name),Person(Name),Department,p,true));}
}
public sealed class MaintenanceSqlFault:SaveChangesInterceptor
{
    public bool Enabled {get;set;}
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data,int result,CancellationToken cancellationToken=default)
    {if(Enabled&&data.Context!.ChangeTracker.Entries<ServiceAction>().Any())throw new IOException("Synthetic failure after SQL service save, before commit");return base.SavedChangesAsync(data,result,cancellationToken);}
}
