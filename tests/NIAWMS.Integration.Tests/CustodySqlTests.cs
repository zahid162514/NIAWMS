using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Integration.Tests;
// Day09 only. Actual SQL Server, independent contexts, exact server allowlist and a fresh retained database.
public sealed class CustodySqlTests
{
    [Fact]public async Task INT08To11_CustodyUniqueness_InspectedReturn_Rollback_ReplayAndCancellationRace()
    {
        var raw=Environment.GetEnvironmentVariable("NIAWMS_TEST_CONNECTION_STRING")??throw new InvalidOperationException("SQL integration is deferred until an isolated connection is supplied.");
        var sql=new SqlConnectionStringBuilder(raw);
        if(!sql.InitialCatalog.StartsWith("Niawms_Test_",StringComparison.Ordinal)||sql.InitialCatalog.Length<20
            ||!string.Equals(sql.DataSource,Environment.GetEnvironmentVariable("NIAWMS_TEST_ALLOWED_SERVER"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("An exact allowlisted server and isolated test database are required.");
        sql.InitialCatalog+="_Custody";
        var clock=new CustodySqlClock(DateTimeOffset.UtcNow);var commandFault=new CustodySqlCommandFault();var commitFault=new CustodySqlCommitFault();
        var services=new ServiceCollection();services.AddLogging();
        services.AddNiawms(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:Niawms",sql.ConnectionString}}).Build());
        services.AddDbContext<NiawmsDbContext>(o=>o.UseSqlServer(sql.ConnectionString,s=>s.MaxBatchSize(1)).AddInterceptors(commandFault,commitFault));
        services.AddSingleton<IClock>(clock);services.AddScoped<CustodySqlActor>();services.AddScoped<ICurrentActor>(s=>s.GetRequiredService<CustodySqlActor>());
        await using var provider=services.BuildServiceProvider();Guid camera,laptop,bin;
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();if(await db.Database.CanConnectAsync())throw new InvalidOperationException("Existing targets are never reset. Supply a fresh database.");await db.Database.MigrateAsync();
            db.Departments.AddRange(new Department{Id=CustodySqlActor.Department,Code="SYNTH-P",Name="Synthetic Production"},new Department{Id=CustodySqlActor.OtherDepartment,Code="SYNTH-I",Name="Synthetic IT"});
            foreach(var name in new[]{"OperatorA","OperatorB","Employee","DepartmentManager","Auditor"})
            {
                var id=CustodySqlActor.User(name);db.Users.Add(new(){Id=id,UserName="synthetic-"+name,NormalizedUserName=("synthetic-"+name).ToUpperInvariant(),MustChangePassword=false});
                db.Employees.Add(new(){Id=CustodySqlActor.Person(name),UserId=id,EmployeeCode="SYNTH-"+name,DisplayName="Synthetic "+name,DepartmentId=CustodySqlActor.Department});
            }
            var category=new Category("SYNTH","Synthetic equipment",clock.UtcNow);var warehouse=new Warehouse("MAIN","Synthetic warehouse",clock.UtcNow);var location=new StorageLocation(warehouse.Id,"A","Synthetic receiving room",clock.UtcNow);bin=location.Id;
            var item=new CatalogItem("SERIAL","Synthetic serialized equipment",category.Id,TrackingType.Serialized,"EA",clock.UtcNow);
            var a=new Asset("SYNTH-CAM",item.Id,TrackingType.Serialized,"SYNTHETIC-CAM","Fixture","Camera",bin,AssetCondition.Good,clock.UtcNow);camera=a.Id;
            var b=new Asset("SYNTH-IT",item.Id,TrackingType.Serialized,"SYNTHETIC-IT","Fixture","Laptop",bin,AssetCondition.Good,clock.UtcNow);laptop=b.Id;db.AddRange(category,warehouse,location,item,a,b);await db.SaveChangesAsync();
        }
        async Task<T> Run<T>(string name,Func<IServiceProvider,Task<T>> work)
        {await using var scope=provider.CreateAsyncScope();scope.ServiceProvider.GetRequiredService<CustodySqlActor>().Name=name;return await work(scope.ServiceProvider);}
        async Task<EquipmentRequest> Approved(Guid asset)
        {
            return await Run("OperatorA",async s=>{
                var db=s.GetRequiredService<NiawmsDbContext>();var r=new EquipmentRequest(CustodySqlActor.Person("Employee"),asset,"Synthetic approved recording",clock.UtcNow.AddHours(-1),clock.UtcNow.AddDays(1),clock.UtcNow);
                r.Submit(CustodySqlActor.Department,clock.UtcNow);r.Decide(true,clock.UtcNow);db.EquipmentRequests.Add(r);
                db.ApprovalDecisions.Add(new(r,CustodySqlActor.Person("DepartmentManager"),CustodySqlActor.User("DepartmentManager"),true,"Synthetic fixture approval",clock.UtcNow));await db.SaveChangesAsync();return r;
            });
        }
        Task<Asset> Asset(Guid id)=>Run("OperatorA",s=>s.GetRequiredService<NiawmsDbContext>().Assets.AsNoTracking().SingleAsync(a=>a.Id==id));
        Task<EquipmentRequest> Request(Guid id)=>Run("OperatorA",s=>s.GetRequiredService<NiawmsDbContext>().EquipmentRequests.AsNoTracking().SingleAsync(r=>r.Id==id));
        async Task<CheckoutAssetCommand> IssueCommand(EquipmentRequest r)=>new(r.Id,r.AssetId,AssetCondition.Good,r.RowVersion,(await Asset(r.AssetId)).RowVersion,Guid.NewGuid());
        Task<OperationResult> Issue(CheckoutAssetCommand c,string actor="OperatorA")=>Run(actor,s=>s.GetRequiredService<ICustodyService>().CheckoutAsync(c));
        async Task<ReturnAssetCommand> ReturnCommand(Guid id)
        {
            var d=await Run("OperatorA",s=>s.GetRequiredService<ICustodyService>().DetailsAsync(id));
            return new(id,d.Custody.AssetId,bin,AssetCondition.Good,"",InspectionOutcome.Passed,"Synthetic complete healthy inspection",true,d.Custody.RowVersion,d.AssetVersion,d.RequestVersion,Guid.NewGuid());
        }
        Task<OperationResult> Receive(ReturnAssetCommand c,string actor="OperatorA")=>Run(actor,s=>s.GetRequiredService<ICustodyService>().ReturnAsync(c));
        async Task Consistent()
        {
            await Run("OperatorA",async s=>{
                var db=s.GetRequiredService<NiawmsDbContext>();Assert.False(await db.OperationReceipts.AnyAsync(r=>r.CompletedAtUtc==null));
                foreach(var custody in await db.AssetCustodies.AsNoTracking().ToArrayAsync())
                {
                    var h=await db.Checkouts.SingleAsync(h=>h.Id==custody.CheckoutId);var r=await db.EquipmentRequests.SingleAsync(r=>r.Id==h.RequestId);
                    Assert.Equal(h.AssetId,custody.AssetId);Assert.Equal(h.EmployeeId,custody.EmployeeId);
                    Assert.Equal(custody.ClosedAtUtc is null?RequestState.Issued:RequestState.Closed,r.State);
                    Assert.Equal(custody.ClosedAtUtc is null?0:1,await db.ReturnRecords.CountAsync(x=>x.CustodyId==custody.Id));
                }
                Assert.Empty(await db.StockBalances.ToArrayAsync());Assert.Empty(await db.StockMovements.ToArrayAsync());return true;
            });
        }
        // INT08: independent actors/contexts with the same asset version and different approved requests.
        var first=await Approved(camera);var second=await Approved(camera);var firstCommand=await IssueCommand(first);var secondCommand=await IssueCommand(second);var original=await Asset(camera);
        var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<(bool Success,OperationResult? Result)> Compete(CheckoutAssetCommand command,string actor)
        {
            await start.Task;try{return(true,await Issue(command,actor));}catch(RuleException e)when(e.Code is "Conflict" or "AssetAlreadyIssued"){return(false,null);}
        }
        var c1=Task.Run(()=>Compete(firstCommand,"OperatorA"));var c2=Task.Run(()=>Compete(secondCommand,"OperatorB"));start.SetResult();var competed=await Task.WhenAll(c1,c2);var winner=Assert.Single(competed,x=>x.Success).Result!;
        Assert.Single(await Run("OperatorA",s=>s.GetRequiredService<NiawmsDbContext>().AssetCustodies.ToArrayAsync()));Assert.Equal(1,await Run("OperatorA",s=>s.GetRequiredService<NiawmsDbContext>().EquipmentRequests.CountAsync(r=>r.State==RequestState.Approved)));
        var afterIssue=await Asset(camera);Assert.Equal(original.UpdatedAtUtc,afterIssue.UpdatedAtUtc);Assert.NotEqual(original.RowVersion,afterIssue.RowVersion);await Consistent();
        // Correct actor/key replays the winning issue even though the request is now Issued.
        var winningRequest=await Run("OperatorA",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();var checkoutId=await db.AssetCustodies.Where(x=>x.Id==winner.Id).Select(x=>x.CheckoutId).SingleAsync();return await db.Checkouts.AsNoTracking().SingleAsync(h=>h.Id==checkoutId);});
        var winningCommand=winningRequest.RequestId==first.Id?firstCommand:secondCommand;var winningActor=winningRequest.RequestId==first.Id?"OperatorA":"OperatorB";Assert.Equal(winner,await Issue(winningCommand,winningActor));
        // Direct engine constraints: a second open custody and duplicate checkout request fail independently of application checks.
        await Run("OperatorA",async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();await using var tx=await db.Database.BeginTransactionAsync();
            var loser=await db.EquipmentRequests.AsNoTracking().SingleAsync(r=>r.State==RequestState.Approved);var duplicateCheckout=new Checkout(loser,CustodySqlActor.User("OperatorA"),AssetCondition.Good,clock.UtcNow);db.Checkouts.Add(duplicateCheckout);await db.SaveChangesAsync();db.AssetCustodies.Add(new AssetCustody(duplicateCheckout));
            var error=await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());Assert.Contains(((SqlException)error.InnerException!).Number,new[]{2601,2627});Assert.Contains("UX_Custody_OneOpenPerAsset",error.InnerException!.Message);await tx.RollbackAsync();return true;
        });
        await Run("OperatorA",async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();var error=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.Checkouts (Id,RequestId,AssetId,EmployeeId,DepartmentIdAtIssue,DueAtUtc,IssuedByUserId,IssuedAtUtc,ConditionOut) SELECT {Guid.NewGuid()},RequestId,AssetId,EmployeeId,DepartmentIdAtIssue,DueAtUtc,IssuedByUserId,IssuedAtUtc,ConditionOut FROM dbo.Checkouts WHERE Id={winningRequest.Id}"));Assert.Contains(error.Number,new[]{2601,2627});return true;
        });
        // INT09: concurrent matching returns under one actor/key yield a single saved inspection/result.
        var healthy=await ReturnCommand(winner.Id);var returnStart=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var rt1=Task.Run(async()=>{await returnStart.Task;return await Receive(healthy);});var rt2=Task.Run(async()=>{await returnStart.Task;return await Receive(healthy);});returnStart.SetResult();var returns=await Task.WhenAll(rt1,rt2);Assert.Equal(returns[0],returns[1]);Assert.Equal(returns[0],await Receive(healthy));
        await Assert.ThrowsAsync<RuleException>(()=>Receive(healthy with{OperationKey=Guid.NewGuid()}));await Consistent();var afterReturn=await Asset(camera);Assert.Equal(afterIssue.UpdatedAtUtc,afterReturn.UpdatedAtUtc);Assert.NotEqual(afterIssue.RowVersion,afterReturn.RowVersion);
        // A healthy physical return allows the remaining approved request to use the same asset; closed history stays intact.
        var remaining=await Run("OperatorA",s=>s.GetRequiredService<NiawmsDbContext>().EquipmentRequests.AsNoTracking().SingleAsync(r=>r.State==RequestState.Approved));
        var again=await Issue(await IssueCommand(remaining));var damage=(await ReturnCommand(again.Id)) with{ConditionIn=AssetCondition.MissingComponents,MissingComponents="Synthetic battery cover",Inspection=InspectionOutcome.Failed,InspectionNotes="Synthetic failed return inspection"};
        var beforeFailed=await Asset(camera);
        // INT10: fail after the actual Return/Ticket inserts, before ServiceAction; then after all actual SQL writes, before commit.
        commandFault.Enabled=true;var commandError=await Assert.ThrowsAsync<DbUpdateException>(()=>Receive(damage));Assert.IsType<IOException>(commandError.InnerException);commandFault.Enabled=false;
        commitFault.Enabled=true;await Assert.ThrowsAsync<IOException>(()=>Receive(damage));commitFault.Enabled=false;
        Assert.Equal(beforeFailed.RowVersion,(await Asset(camera)).RowVersion);Assert.Equal(RequestState.Issued,(await Request(remaining.Id)).State);
        await Run("OperatorA",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();Assert.False(await db.ReturnRecords.AnyAsync(r=>r.CustodyId==again.Id));Assert.Empty(await db.MaintenanceTickets.ToArrayAsync());Assert.Empty(await db.ServiceActions.ToArrayAsync());Assert.False(await db.OperationReceipts.AnyAsync(r=>r.Key==damage.OperationKey));Assert.False(await db.AuditEvents.AnyAsync(a=>a.EntityId==remaining.Id&&a.Action=="RequestReturned"));return true;});
        await Receive(damage);await Receive(damage);Assert.Equal(ServiceStatus.UnderMaintenance,(await Asset(camera)).ServiceStatus);
        await Run("OperatorA",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();Assert.Single(await db.MaintenanceTickets.ToArrayAsync());Assert.Single(await db.ServiceActions.ToArrayAsync());return true;});
        var held=await Approved(camera);await Assert.ThrowsAsync<RuleException>(async()=>await Issue(await IssueCommand(held)));Assert.Equal(RequestState.Approved,(await Request(held.Id)).State);await Consistent();
        // INT11: cancellation and physical handover compete on the same approved request version.
        var contested=await Approved(laptop);var contestedCommand=await IssueCommand(contested);var cancelStart=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> CancelOrIssue(bool cancel)
        {
            await cancelStart.Task;try
            {
                if(cancel)await Run("Employee",s=>s.GetRequiredService<IRequestService>().CancelAsync(new(contested.Id,contested.RowVersion,Guid.NewGuid(),"Synthetic changed plans")));
                else await Issue(contestedCommand);return true;
            }
            catch(RuleException e)when(e.Code is "Conflict" or "InvalidRequestState"){return false;}
        }
        var cancelTask=Task.Run(()=>CancelOrIssue(true));var issueTask=Task.Run(()=>CancelOrIssue(false));cancelStart.SetResult();Assert.Single(await Task.WhenAll(cancelTask,issueTask),x=>x);var final=await Request(contested.Id);
        Assert.Equal(final.State==RequestState.Issued?1:0,await Run("OperatorA",s=>s.GetRequiredService<NiawmsDbContext>().Checkouts.CountAsync(h=>h.RequestId==contested.Id)));await Consistent();
        if(final.State==RequestState.Issued)
        {var active=await Run("OperatorA",s=>s.GetRequiredService<NiawmsDbContext>().AssetCustodies.Where(c=>c.AssetId==laptop&&c.ClosedAtUtc==null).Select(c=>c.Id).SingleAsync());await Receive(await ReturnCommand(active));}
        // Current department changes invalidate issue without rewriting submission history.
        var moved=await Approved(laptop);var movedCommand=await IssueCommand(moved);
        await Run("OperatorA",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();var e=await db.Employees.SingleAsync(e=>e.Id==CustodySqlActor.Person("Employee"));e.DepartmentId=CustodySqlActor.OtherDepartment;await db.SaveChangesAsync();return true;});
        Assert.Equal("RequesterDepartmentChanged",(await Assert.ThrowsAsync<RuleException>(()=>Issue(movedCommand))).Code);Assert.Equal(CustodySqlActor.Department,(await Request(moved.Id)).DepartmentIdAtSubmission);
        await Run("OperatorA",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();var e=await db.Employees.SingleAsync(e=>e.Id==CustodySqlActor.Person("Employee"));e.DepartmentId=CustodySqlActor.Department;await db.SaveChangesAsync();return true;});
        // Persisted own/department/auditor queries, then ordinary healthy return of exceptional equipment.
        var activeResult=await Issue(await IssueCommand(await Request(moved.Id)));
        Assert.Single((await Run("Employee",s=>s.GetRequiredService<ICustodyService>().ListAsync(new()))).Rows);
        Assert.Single((await Run("DepartmentManager",s=>s.GetRequiredService<ICustodyService>().ListAsync(new()))).Rows);
        Assert.Single((await Run("Auditor",s=>s.GetRequiredService<ICustodyService>().ListAsync(new()))).Rows);
        await Run("OperatorA",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Assets SET ServiceStatus=N'Lost' WHERE Id={laptop}");return true;});
        await Receive(await ReturnCommand(activeResult.Id));Assert.Equal(ServiceStatus.Lost,(await Asset(laptop)).ServiceStatus);await Consistent();
        // Direct return uniqueness and required inspection checks survive bypassing Web/Application.
        await Run("OperatorA",async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();var existing=await db.ReturnRecords.AsNoTracking().FirstAsync();
            var duplicate=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.ReturnRecords (Id,CustodyId,AssetId,ReceivingLocationId,ReceivedByUserId,ReceivedAtUtc,ConditionIn,MissingComponents,Inspection,InspectionNotes,PhysicalReceived) SELECT {Guid.NewGuid()},CustodyId,AssetId,ReceivingLocationId,ReceivedByUserId,ReceivedAtUtc,ConditionIn,MissingComponents,Inspection,InspectionNotes,PhysicalReceived FROM dbo.ReturnRecords WHERE Id={existing.Id}"));Assert.Contains(duplicate.Number,new[]{2601,2627});
            var physical=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.ReturnRecords SET PhysicalReceived=0 WHERE Id={existing.Id}"));Assert.Equal(547,physical.Number);return true;
        });
        // Runtime principal cannot rewrite immutable handover/return/service evidence or delete custody.
        await Run("OperatorA",async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();var itemId=await db.Assets.Where(a=>a.Id==camera).Select(a=>a.CatalogItemId).SingleAsync();
            var runtimeAsset=new Asset("SYNTH-RUNTIME",itemId,TrackingType.Serialized,"SYNTHETIC-RUNTIME","Fixture","Runtime grant check",bin,AssetCondition.Good,clock.UtcNow);
            var runtimeRequest=new EquipmentRequest(CustodySqlActor.Person("Employee"),runtimeAsset.Id,"Synthetic runtime permissions handover",clock.UtcNow.AddHours(-1),clock.UtcNow.AddDays(1),clock.UtcNow);runtimeRequest.Submit(CustodySqlActor.Department,clock.UtcNow);runtimeRequest.Decide(true,clock.UtcNow);
            db.AddRange(runtimeAsset,runtimeRequest,new ApprovalDecision(runtimeRequest,CustodySqlActor.Person("DepartmentManager"),CustodySqlActor.User("DepartmentManager"),true,"Runtime permission fixture",clock.UtcNow));await db.SaveChangesAsync();
            var permissions=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"runtime-permissions.sql"));await db.Database.ExecuteSqlRawAsync(permissions.Replace("$(TargetDatabase)",sql.InitialCatalog.Replace("'","''"),StringComparison.Ordinal));
            await db.Database.ExecuteSqlRawAsync("CREATE USER niawms_custody_permission_fixture WITHOUT LOGIN; ALTER ROLE niawms_runtime ADD MEMBER niawms_custody_permission_fixture;");await db.Database.OpenConnectionAsync();
            try
            {
                await db.Database.ExecuteSqlRawAsync("EXECUTE AS USER=N'niawms_custody_permission_fixture';");
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.Checkouts',N'OBJECT',N'UPDATE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.ReturnRecords',N'OBJECT',N'DELETE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.ServiceActions',N'OBJECT',N'UPDATE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.AssetCustodies',N'OBJECT',N'DELETE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.AssetCustodies',N'OBJECT',N'UPDATE',N'EmployeeId',N'COLUMN') AS [Value]").SingleAsync());
                Assert.Equal(1,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.AssetCustodies',N'OBJECT',N'UPDATE',N'ClosedAtUtc',N'COLUMN') AS [Value]").SingleAsync());
                var app=s.GetRequiredService<ICustodyService>();var op=await app.CheckoutAsync(new(runtimeRequest.Id,runtimeAsset.Id,AssetCondition.Good,runtimeRequest.RowVersion,runtimeAsset.RowVersion,Guid.NewGuid()));
                var detail=await app.DetailsAsync(op.Id);await app.ReturnAsync(new(op.Id,runtimeAsset.Id,bin,AssetCondition.Good,"",InspectionOutcome.Passed,"Synthetic runtime inspection",true,detail.Custody.RowVersion,detail.AssetVersion,detail.RequestVersion,Guid.NewGuid()));
                Assert.NotNull((await app.DetailsAsync(op.Id)).Custody.ClosedAtUtc);
            }
            finally{await db.Database.ExecuteSqlRawAsync("REVERT;");await db.Database.CloseConnectionAsync();}return true;
        });
        await Consistent();
        // Retain this explicit isolated test database for evidence. No unknown database is reset or dropped.
    }
}
public sealed class CustodySqlActor:ICurrentActor
{
    public static readonly Guid Department=Guid.Parse("14141414-1414-1414-1414-141414141414"),OtherDepartment=Guid.Parse("15151515-1515-1515-1515-151515151515");
    public string Name {get;set;}="OperatorA";
    private static int Index(string name)=>name switch{"OperatorA"=>1,"OperatorB"=>2,"Employee"=>3,"DepartmentManager"=>4,_=>5};
    public static Guid User(string name)=>Guid.Parse($"00000000-0000-0000-0000-{700+Index(name):D12}");
    public static Guid Person(string name)=>Guid.Parse($"00000000-0000-0000-0000-{800+Index(name):D12}");
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default)
    {
        var role=Name.StartsWith("Operator",StringComparison.Ordinal)?"WarehouseOperator":Name;var permissions=CatalogPermissions.ForRoles([role]);permissions.UnionWith(RequestPermissions.ForRoles([role]));permissions.UnionWith(CustodyPermissions.ForRoles([role]));
        return Task.FromResult(new ActorContext(User(Name),Person(Name),Department,permissions,true));
    }
}
public sealed class CustodySqlClock(DateTimeOffset now):IClock{public DateTimeOffset UtcNow=>now;}
public sealed class CustodySqlCommandFault:DbCommandInterceptor
{
    public bool Enabled {get;set;}
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default)
    {
        if(Enabled&&command.CommandText.Contains("INSERT INTO [ServiceActions]",StringComparison.Ordinal))throw new IOException("Synthetic failure after SQL return/ticket insert, before service action");
        return base.ReaderExecutingAsync(command,data,result,cancellationToken);
    }
}
public sealed class CustodySqlCommitFault:SaveChangesInterceptor
{
    public bool Enabled {get;set;}
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data,int result,CancellationToken cancellationToken=default)
    {
        if(Enabled&&data.Context!.ChangeTracker.Entries<ReturnRecord>().Any())throw new IOException("Synthetic failure after actual SQL save before commit");
        return base.SavedChangesAsync(data,result,cancellationToken);
    }
}
