using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Organization;
using NIAWMS.Application.Requests;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Integration.Tests;
// Deferred to Day09: genuine SQL Server only; no fallback, reset or automatic database deletion.
public sealed class RequestSqlTests
{
    [Fact]public async Task G05_RequestScope_Replay_Constraints_RacesAndAtomicRollback()
    {
        var raw=Environment.GetEnvironmentVariable("NIAWMS_TEST_CONNECTION_STRING")??throw new InvalidOperationException("SQL integration is deferred until an isolated connection is supplied.");
        var sql=new SqlConnectionStringBuilder(raw);
        if(!sql.InitialCatalog.StartsWith("Niawms_Test_",StringComparison.Ordinal)||sql.InitialCatalog.Length<20
            ||!string.Equals(sql.DataSource,Environment.GetEnvironmentVariable("NIAWMS_TEST_ALLOWED_SERVER"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("An exact allowlisted server and isolated test database are required.");
        sql.InitialCatalog+="_Requests";
        var fault=new RequestSqlFault();var services=new ServiceCollection();services.AddLogging();
        services.AddNiawms(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:Niawms",sql.ConnectionString}}).Build());
        services.AddDbContext<NiawmsDbContext>(o=>o.UseSqlServer(sql.ConnectionString).AddInterceptors(fault));
        services.AddScoped<RequestSqlActor>();services.AddScoped<ICurrentActor>(s=>s.GetRequiredService<RequestSqlActor>());
        await using var provider=services.BuildServiceProvider();Guid asset;
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();if(await db.Database.CanConnectAsync())throw new InvalidOperationException("Existing targets are never reset. Supply a fresh database.");
            await db.Database.MigrateAsync();var now=DateTimeOffset.UtcNow;
            db.Departments.AddRange(new Department{Id=RequestSqlActor.Department,Code="SYNTH-P",Name="Synthetic Production"},new Department{Id=RequestSqlActor.OtherDepartment,Code="SYNTH-I",Name="Synthetic IT"});
            foreach(var name in new[]{"Employee","Manager","OtherManager"})
            {
                var id=RequestSqlActor.User(name);db.Users.Add(new(){Id=id,UserName="synthetic-"+name,NormalizedUserName=("synthetic-"+name).ToUpperInvariant(),MustChangePassword=false});
                db.Employees.Add(new(){Id=RequestSqlActor.Person(name),UserId=id,EmployeeCode="SYNTH-"+name,DisplayName="Synthetic "+name,DepartmentId=name=="OtherManager"?RequestSqlActor.OtherDepartment:RequestSqlActor.Department});
            }
            var c=new Category("SYNTH","Synthetic cameras",now);var w=new Warehouse("MAIN","Synthetic warehouse",now);var l=new StorageLocation(w.Id,"A","Synthetic room",now);
            var item=new CatalogItem("CAMERA","Synthetic camera",c.Id,TrackingType.Serialized,"EA",now);var a=new Asset("SYNTH-CAM-01",item.Id,TrackingType.Serialized,"SYNTHETIC","Fixture","Camera",l.Id,AssetCondition.Good,now);
            db.AddRange(c,w,l,item,a);asset=a.Id;await db.SaveChangesAsync();
        }
        async Task<T> Run<T>(string actor,Func<IServiceProvider,Task<T>> work)
        {await using var scope=provider.CreateAsyncScope();scope.ServiceProvider.GetRequiredService<RequestSqlActor>().Name=actor;return await work(scope.ServiceProvider);}
        await Run("Employee",async s=>{
            var directory=s.GetRequiredService<NIAWMS.Application.Organization.IPeopleDirectory>();
            var db=s.GetRequiredService<NiawmsDbContext>();var userId=RequestSqlActor.User("Employee");
            var employee=await db.Employees.SingleAsync(e=>e.UserId==userId);
            var department=await db.Departments.SingleAsync(d=>d.Id==employee.DepartmentId);
            var user=await db.Users.SingleAsync(u=>u.Id==userId);
            Assert.Equal(new RequestPerson(employee.Id,department.Id,employee.DisplayName),await directory.PersonAsync(userId));
            Assert.Null(await directory.PersonAsync(Guid.NewGuid()));
            employee.IsActive=false;await db.SaveChangesAsync();Assert.Null(await directory.PersonAsync(userId));
            employee.IsActive=true;department.IsActive=false;await db.SaveChangesAsync();Assert.Null(await directory.PersonAsync(userId));
            department.IsActive=true;user.IsActive=false;await db.SaveChangesAsync();Assert.Null(await directory.PersonAsync(userId));
            user.IsActive=true;user.MustChangePassword=true;await db.SaveChangesAsync();Assert.Null(await directory.PersonAsync(userId));
            user.MustChangePassword=false;await db.SaveChangesAsync();Assert.NotNull(await directory.PersonAsync(userId));
            return true;
        });
        Task<EquipmentRequest> Read(Guid id)=>Run("Employee",s=>s.GetRequiredService<NiawmsDbContext>().EquipmentRequests.AsNoTracking().SingleAsync(x=>x.Id==id));
        Task<OperationResult> Save(SaveDraftCommand c)=>Run("Employee",s=>s.GetRequiredService<IRequestService>().SaveAsync(c));
        async Task<EquipmentRequest> Submit()
        {
            var result=await Save(new(null,asset,"Synthetic field recording",DateTimeOffset.UtcNow.AddHours(1),DateTimeOffset.UtcNow.AddDays(1),[],Guid.NewGuid()));var r=await Read(result.Id);
            await Run("Employee",s=>s.GetRequiredService<IRequestService>().SubmitAsync(new(r.Id,r.RowVersion,Guid.NewGuid())));return await Read(r.Id);
        }
        Task<OperationResult> Decide(EquipmentRequest r,Guid key)=>Run("Manager",s=>s.GetRequiredService<IRequestService>().DecideAsync(new(r.Id,r.RowVersion,key,"Independent fixture approval",true)));
        var draftCommand=new SaveDraftCommand(null,asset,"Private synthetic draft",DateTimeOffset.UtcNow.AddHours(1),DateTimeOffset.UtcNow.AddDays(1),[],Guid.NewGuid());
        var saved=await Save(draftCommand);Assert.Equal(saved,await Save(draftCommand));Assert.Null(saved.Balance);
        Assert.Equal("NotFound",(await Assert.ThrowsAsync<RuleException>(()=>Run("Manager",s=>s.GetRequiredService<IRequestService>().DetailsAsync(saved.Id)))).Code);
        var r=await Submit();Assert.Equal(RequestSqlActor.Department,r.DepartmentIdAtSubmission);
        Assert.Equal("NotFound",(await Assert.ThrowsAsync<RuleException>(()=>Run("OtherManager",s=>s.GetRequiredService<IRequestService>().DecideAsync(new(r.Id,r.RowVersion,Guid.NewGuid(),"Forged",true))))).Code);
        // Same key through independent contexts: one immutable decision/result/audit.
        var key=Guid.NewGuid();var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var one=Task.Run(async()=>{await start.Task;return await Decide(r,key);});var two=Task.Run(async()=>{await start.Task;return await Decide(r,key);});start.SetResult();
        var results=await Task.WhenAll(one,two);Assert.Equal(results[0],results[1]);Assert.Equal(results[0],await Decide(r,key));
        var approved=await Read(r.Id);Assert.Equal(RequestState.Approved,approved.State);Assert.NotEqual(r.RowVersion,approved.RowVersion);
        await Assert.ThrowsAsync<RuleException>(()=>Decide(r,Guid.NewGuid()));
        await Run("Manager",async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();Assert.Single(await db.ApprovalDecisions.Where(x=>x.RequestId==r.Id).ToArrayAsync());
            Assert.Equal(1,await db.AuditEvents.CountAsync(x=>x.EntityId==r.Id&&x.Action=="RequestApproved"));Assert.False(await db.OperationReceipts.AnyAsync(x=>x.CompletedAtUtc==null));
            Assert.Empty(await db.StockMovements.ToArrayAsync());Assert.Empty(await db.StockBalances.ToArrayAsync());
            // Unique decision and composite owner FK/independence are enforced by the engine, even for direct inserts.
            var duplicate=new ApprovalDecision(approved,RequestSqlActor.Person("Manager"),RequestSqlActor.User("Manager"),true,"Duplicate",DateTimeOffset.UtcNow);db.ApprovalDecisions.Add(duplicate);
            var error=await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());Assert.Contains(((SqlException)error.InnerException!).Number,new[]{2601,2627});db.ChangeTracker.Clear();
            var rawSelf=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.ApprovalDecisions (Id,RequestId,RequesterEmployeeId,ReviewerEmployeeId,ActorUserId,Approved,Reason,DecidedAtUtc) VALUES ({Guid.NewGuid()},{saved.Id},{RequestSqlActor.Person("Employee")},{RequestSqlActor.Person("Employee")},{RequestSqlActor.User("Employee")},1,N'',{DateTimeOffset.UtcNow})"));Assert.Equal(547,rawSelf.Number);
            var forgedOwner=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.ApprovalDecisions (Id,RequestId,RequesterEmployeeId,ReviewerEmployeeId,ActorUserId,Approved,Reason,DecidedAtUtc) VALUES ({Guid.NewGuid()},{saved.Id},{RequestSqlActor.Person("OtherManager")},{RequestSqlActor.Person("Manager")},{RequestSqlActor.User("Manager")},1,N'',{DateTimeOffset.UtcNow})"));Assert.Equal(547,forgedOwner.Number);
            var reversedDates=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.EquipmentRequests SET ExpectedReturnUtc=RequiredFromUtc WHERE Id={saved.Id}"));Assert.Equal(547,reversedDates.Number);
            return true;
        });
        // Shared SQL transaction: fault after final SaveChanges has actually sent decision/state/audit/receipt to SQL, before commit.
        var failed=await Submit();var failedKey=Guid.NewGuid();fault.Fail=true;await Assert.ThrowsAsync<IOException>(()=>Decide(failed,failedKey));fault.Fail=false;
        Assert.Equal(RequestState.Submitted,(await Read(failed.Id)).State);
        await Run("Manager",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();Assert.False(await db.ApprovalDecisions.AnyAsync(x=>x.RequestId==failed.Id));Assert.False(await db.OperationReceipts.AnyAsync(x=>x.Key==failedKey));Assert.False(await db.AuditEvents.AnyAsync(x=>x.EntityId==failed.Id&&x.Action=="RequestApproved"));return true;});
        await Decide(failed,failedKey);
        // Approve/cancel race on the same expected rowversion: one transition and no mixed committed result.
        var contested=await Submit();var race=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Compete(bool cancel)
        {
            await race.Task;try
            {
                if(cancel)await Run("Employee",s=>s.GetRequiredService<IRequestService>().CancelAsync(new(contested.Id,contested.RowVersion,Guid.NewGuid(),"Changed plans")));
                else await Decide(contested,Guid.NewGuid());return true;
            }
            catch(RuleException e)when(e.Code is "Conflict" or "InvalidRequestState"){return false;}
        }
        var cancel=Task.Run(()=>Compete(true));var approve=Task.Run(()=>Compete(false));race.SetResult();Assert.Single(await Task.WhenAll(cancel,approve),x=>x);
        var final=await Read(contested.Id);await Run("Manager",async s=>{var db=s.GetRequiredService<NiawmsDbContext>();Assert.Equal(final.State==RequestState.Approved?1:0,await db.ApprovalDecisions.CountAsync(x=>x.RequestId==final.Id));Assert.False(await db.OperationReceipts.AnyAsync(x=>x.CompletedAtUtc==null));return true;});
        // Runtime identity can append decisions but cannot rewrite or delete them.
        await Run("Manager",async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();var permissions=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"runtime-permissions.sql"));
            await db.Database.ExecuteSqlRawAsync(permissions.Replace("$(TargetDatabase)",sql.InitialCatalog.Replace("'","''"),StringComparison.Ordinal));
            await db.Database.ExecuteSqlRawAsync("CREATE USER niawms_request_permission_fixture WITHOUT LOGIN; ALTER ROLE niawms_runtime ADD MEMBER niawms_request_permission_fixture;");
            await db.Database.OpenConnectionAsync();try
            {
                await db.Database.ExecuteSqlRawAsync("EXECUTE AS USER=N'niawms_request_permission_fixture';");
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.ApprovalDecisions',N'OBJECT',N'UPDATE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.ApprovalDecisions',N'OBJECT',N'DELETE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.EquipmentRequests',N'OBJECT',N'DELETE') AS [Value]").SingleAsync());
            }
            finally{await db.Database.ExecuteSqlRawAsync("REVERT;");await db.Database.CloseConnectionAsync();}return true;
        });
        // Retain this explicitly allowlisted isolated database as Day09 evidence.
    }
}
public sealed class RequestSqlActor:ICurrentActor
{
    public static readonly Guid Department=Guid.Parse("12121212-1212-1212-1212-121212121212"),OtherDepartment=Guid.Parse("13131313-1313-1313-1313-131313131313");
    public string Name {get;set;}="Employee";
    private static int Index(string name)=>name=="Employee"?1:name=="Manager"?2:3;
    public static Guid User(string name)=>Guid.Parse($"00000000-0000-0000-0000-{500+Index(name):D12}");
    public static Guid Person(string name)=>Guid.Parse($"00000000-0000-0000-0000-{600+Index(name):D12}");
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default)=>Task.FromResult(new ActorContext(User(Name),Person(Name),Name=="OtherManager"?OtherDepartment:Department,RequestPermissions.ForRoles([Name=="Employee"?"Employee":"DepartmentManager"]),true));
}
public sealed class RequestSqlFault:SaveChangesInterceptor
{
    public bool Fail {get;set;}
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e,int result,CancellationToken cancellationToken=default)
    {
        if(Fail&&e.Context!.ChangeTracker.Entries<ApprovalDecision>().Any())throw new IOException("Synthetic failure after SQL save before commit");
        return base.SavedChangesAsync(e,result,cancellationToken);
    }
}
