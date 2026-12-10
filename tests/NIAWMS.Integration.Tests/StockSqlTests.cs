using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Integration.Tests;

// Day09 only. Real SQL transactions/rowversions/indexes; never replace with an in-memory provider.
public sealed class StockSqlTests
{
    [Fact]public async Task INT01To04_FirstBalance_Races_Constraints_Versions_AndRuntimeGrants()
    {
        var raw=Environment.GetEnvironmentVariable("NIAWMS_TEST_CONNECTION_STRING")??throw new InvalidOperationException("Stock SQL integration is deferred until an isolated test connection is supplied.");
        var sql=new SqlConnectionStringBuilder(raw);
        if(!sql.InitialCatalog.StartsWith("Niawms_Test_",StringComparison.Ordinal)||sql.InitialCatalog.Length<20
            ||!string.Equals(sql.DataSource,Environment.GetEnvironmentVariable("NIAWMS_TEST_ALLOWED_SERVER"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("An explicitly allowlisted, isolated SQL target is required.");
        sql.InitialCatalog+="_Stock";
        var fault=new StockSqlFault();
        var services=new ServiceCollection();services.AddLogging();
        services.AddNiawms(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:Niawms",sql.ConnectionString}}).Build());
        services.AddDbContext<NiawmsDbContext>(o=>o.AddInterceptors(fault));
        services.AddScoped<StockSqlActor>();services.AddScoped<ICurrentActor>(s=>s.GetRequiredService<StockSqlActor>());
        await using var provider=services.BuildServiceProvider();
        Guid item,binA,binB,employee,department;
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            if(await db.Database.CanConnectAsync())throw new InvalidOperationException("Use a fresh non-existing test database. Existing databases are never reset.");
            await db.Database.MigrateAsync();
            db.Users.AddRange(new ApplicationUser{Id=StockSqlActor.First,UserName="synthetic-stock-actor",NormalizedUserName="SYNTHETIC-STOCK-ACTOR"},
                new ApplicationUser{Id=StockSqlActor.Second,UserName="synthetic-stock-actor-2",NormalizedUserName="SYNTHETIC-STOCK-ACTOR-2"});
            var d=new Department{Code="STOCK-SYNTH",Name="Synthetic stock department"};db.Departments.Add(d);
            var e=new Employee{EmployeeCode="STOCK-SYNTH-01",DisplayName="Synthetic recipient",DepartmentId=d.Id};db.Employees.Add(e);
            await db.SaveChangesAsync();department=d.Id;employee=e.Id;
            var catalog=scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var category=await catalog.SaveMasterAsync(new(MasterKind.Category,null,"SUPPLIES","Supplies",true,null,[]));
            var warehouse=await catalog.SaveMasterAsync(new(MasterKind.Warehouse,null,"MAIN","Main",true,null,[]));
            binA=await catalog.SaveMasterAsync(new(MasterKind.Location,null,"A","Bin A",true,warehouse,[]));
            binB=await catalog.SaveMasterAsync(new(MasterKind.Location,null,"B","Bin B",true,warehouse,[]));
            item=await catalog.SaveItemAsync(new(null,"CABLE","Synthetic cables",category,TrackingType.Quantity,"EA",true,[]));
        }
        // R09: verify shared lookup and target query composition on the same isolated fixture.
        await using (var scope = provider.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IStockStore>();
            var db = scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            var lookups = await store.LookupsAsync();
            Assert.Equal(item, Assert.Single(lookups.Items).Id);
            Assert.Equal(new[] { binA, binB }, lookups.Locations.Select(x => x.Id).ToArray());
            var target = await store.TargetAsync(item, binA);
            Assert.NotNull(target);
            Assert.Equal(item, target.Item.Id);
            Assert.Equal(binA, target.Location.Id);
            Assert.Equal(0m, target.Balance);
            Assert.Null(await store.TargetAsync(Guid.NewGuid(), binA));
            Assert.Null(await store.TargetAsync(item, Guid.NewGuid()));
            Assert.Empty(db.ChangeTracker.Entries());
        }
        ReceiveStockCommand Receive(decimal amount,Guid? key=null,Guid? bin=null)=>new(item,bin??binA,amount,"Synthetic receipt",DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6)),key??Guid.NewGuid());
        IssueStockCommand Issue(decimal amount)=>new(item,binA,amount,employee,null,"Synthetic consumption",Guid.NewGuid());
        async Task<PostedOperation> PostReceive(ReceiveStockCommand command)
        {await using var scope=provider.CreateAsyncScope();return await scope.ServiceProvider.GetRequiredService<IStockService>().ReceiveAsync(command);}
        async Task<PostedOperation> PostIssue(IssueStockCommand command,Guid? actor=null)
        {
            await using var scope=provider.CreateAsyncScope();if(actor is {} id)scope.ServiceProvider.GetRequiredService<StockSqlActor>().Id=id;
            return await scope.ServiceProvider.GetRequiredService<IStockService>().IssueAsync(command);
        }
        async Task Check(decimal expectedA)
        {
            await using var scope=provider.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            Assert.Equal(expectedA,await db.StockBalances.Where(x=>x.CatalogItemId==item&&x.StorageLocationId==binA).Select(x=>x.Quantity).SingleAsync());
            foreach(var balance in await db.StockBalances.AsNoTracking().ToListAsync())
                Assert.Equal(balance.Quantity,await db.StockMovementLines.Where(x=>x.CatalogItemId==balance.CatalogItemId&&x.StorageLocationId==balance.StorageLocationId).SumAsync(x=>x.SignedQuantity));
            Assert.False(await db.OperationReceipts.AnyAsync(x=>x.CompletedAtUtc==null));
            Assert.Equal(await db.StockMovements.CountAsync(),await db.AuditEvents.CountAsync(x=>x.EntityType=="StockMovement"));
            Assert.Equal(await db.StockMovements.CountAsync(),await db.OperationReceipts.CountAsync());
        }

        // INT01: immutable ledger +100/-5, original replay result remains 100 after live stock reaches 95.
        var original=Receive(100);var received=await PostReceive(original);await PostIssue(Issue(5));
        Assert.Equal(received,await PostReceive(original));await Check(95);
        await using(var scope=provider.CreateAsyncScope())
        {
            var service=scope.ServiceProvider.GetRequiredService<IStockService>();
            var result=await service.MovementAsync(received.MovementId);
            Assert.Equal(StockSqlActor.First,result.Movement.ActorId);Assert.Equal(100,result.Movement.Lines.Single().BalanceAfter);
            var lastIssue=await scope.ServiceProvider.GetRequiredService<NiawmsDbContext>().StockMovements.SingleAsync(x=>x.Type==StockMovementType.Issue);
            Assert.Equal(employee,lastIssue.RecipientEmployeeId);
            var store = scope.ServiceProvider.GetRequiredService<IStockStore>();
            var page = await store.BalancesAsync(new("CABLE", binA, false, 1));
            Assert.Equal(1, page.Total);
            Assert.Equal(95m, Assert.Single(page.Rows).Quantity);
            var next = await store.BalancesAsync(new("CABLE", binA, false, 2));
            Assert.Equal(1, next.Total);
            Assert.Empty(next.Rows);

        }
        Assert.Equal("IdempotencyConflict",(await Assert.ThrowsAsync<RuleException>(()=>PostReceive(original with{Quantity=101}))).Code);
        // INT02: synchronize outside all database locks, then use independent scoped contexts/connections.
        var duplicate=Receive(2);var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retry1=Task.Run(async()=>{await start.Task;return await PostReceive(duplicate);});
        var retry2=Task.Run(async()=>{await start.Task;return await PostReceive(duplicate);});
        start.SetResult();var retries=await Task.WhenAll(retry1,retry2);Assert.Equal(retries[0],retries[1]);await Check(97);
        // First-balance creation for two differently keyed receipts still creates a single item/bin row.
        var firstA=Receive(2,bin:binB);var firstB=Receive(3,bin:binB);var firstStart=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first1=Task.Run(async()=>{await firstStart.Task;return await PostReceive(firstA);});
        var first2=Task.Run(async()=>{await firstStart.Task;return await PostReceive(firstB);});
        firstStart.SetResult();await Task.WhenAll(first1,first2);
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            Assert.Single(await db.StockBalances.Where(x=>x.CatalogItemId==item&&x.StorageLocationId==binB).ToListAsync());
            Assert.Equal(5,await db.StockBalances.Where(x=>x.CatalogItemId==item&&x.StorageLocationId==binB).Select(x=>x.Quantity).SingleAsync());
        }
        // INT03: reduce A to 10 through the normal ledger, then race independent actors issuing seven.
        await PostIssue(Issue(87));var issueStart=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> TryIssue(Guid actor)
        {
            await issueStart.Task;
            try{await PostIssue(Issue(7),actor);return true;}
            catch(RuleException error)when(error.Code is "Conflict" or "InsufficientStock"){return false;}
        }
        var issue1=Task.Run(()=>TryIssue(StockSqlActor.First));var issue2=Task.Run(()=>TryIssue(StockSqlActor.Second));
        issueStart.SetResult();Assert.Single(await Task.WhenAll(issue1,issue2),x=>x);await Check(3);

        // INT04: fail after in-memory mutation, then after actual SQL writes but before transaction commit.
        foreach(var mode in new[]{1,2})
        {
            var command=Receive(1);fault.Mode=mode;
            await Assert.ThrowsAsync<IOException>(()=>PostReceive(command));fault.Mode=0;
            await Check(mode==1?3:4);await PostReceive(command);await Check(mode==1?4:5);
        }
        // Real stale rowversion; restore the test-only direct write before reconciliation.
        await using(var scope1=provider.CreateAsyncScope())await using(var scope2=provider.CreateAsyncScope())
        {
            var db1=scope1.ServiceProvider.GetRequiredService<NiawmsDbContext>();var db2=scope2.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            var b1=await db1.StockBalances.SingleAsync(x=>x.CatalogItemId==item&&x.StorageLocationId==binA);
            var b2=await db2.StockBalances.SingleAsync(x=>x.CatalogItemId==item&&x.StorageLocationId==binA);var version=b1.RowVersion.ToArray();
            b1.ApplyDelta(1,"EA",DateTimeOffset.UtcNow);await db1.SaveChangesAsync();Assert.NotEqual(version,b1.RowVersion);
            b2.ApplyDelta(1,"EA",DateTimeOffset.UtcNow);await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>db2.SaveChangesAsync());
            b1.ApplyDelta(-1,"EA",DateTimeOffset.UtcNow);await db1.SaveChangesAsync();
        }
        await Check(5);
        // Master deactivation and receipt contend on the same location guard. Both cannot succeed.
        Guid binC;byte[] binCVersion;Guid warehouseId;
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();warehouseId=await db.Warehouses.Select(x=>x.Id).SingleAsync();
            binC=await scope.ServiceProvider.GetRequiredService<ICatalogService>().SaveMasterAsync(new(MasterKind.Location,null,"C","Race bin",true,warehouseId,[]));
            binCVersion=await db.StorageLocations.Where(x=>x.Id==binC).Select(x=>x.RowVersion).SingleAsync();
        }
        var guardStart=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> GuardedReceipt()
        {
            await guardStart.Task;try{await PostReceive(Receive(1,bin:binC));return true;}
            catch(RuleException error)when(error.Code is "ActiveLocationRequired" or "Conflict"){return false;}
        }
        async Task<bool> DeactivateLocation()
        {
            await guardStart.Task;await using var scope=provider.CreateAsyncScope();
            try{await scope.ServiceProvider.GetRequiredService<ICatalogService>().SaveMasterAsync(new(MasterKind.Location,binC,"C","Race bin",false,warehouseId,binCVersion));return true;}
            catch(RuleException error)when(error.Code is "LocationHoldsStock" or "Conflict"){return false;}
        }
        var guardedReceipt=Task.Run(GuardedReceipt);var deactivation=Task.Run(DeactivateLocation);guardStart.SetResult();
        Assert.Single(await Task.WhenAll(guardedReceipt,deactivation),x=>x);
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            var quantity=await db.StockBalances.Where(x=>x.CatalogItemId==item&&x.StorageLocationId==binC).Select(x=>(decimal?)x.Quantity).SingleOrDefaultAsync()??0;
            if(quantity>0)Assert.True(await db.StorageLocations.Where(x=>x.Id==binC).Select(x=>x.IsActive).SingleAsync());
        }
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            var balance=await db.StockBalances.SingleAsync(x=>x.CatalogItemId==item&&x.StorageLocationId==binA);
            var negative=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.StockBalances SET Quantity=-1 WHERE Id={balance.Id}"));
            Assert.Equal(547,negative.Number);
            db.StockBalances.Add(new StockBalance(item,binA));await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
            var duplicateReceipt=await db.OperationReceipts.AsNoTracking().FirstAsync();
            db.OperationReceipts.Add(new OperationReceipt(duplicateReceipt.ActorId,duplicateReceipt.OperationName,duplicateReceipt.Key,duplicateReceipt.PayloadHash));
            await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
            var header=await db.StockMovements.FirstAsync();var line=await db.StockMovementLines.FirstAsync();
            var zero=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.StockMovementLines (Id,MovementId,CatalogItemId,StorageLocationId,SignedQuantity,UnitCode,BalanceAfter) VALUES ({Guid.NewGuid()},{header.Id},{item},{binA},0,N'EA',0)"));
            Assert.Equal(547,zero.Number);
            var fractional=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.StockMovementLines (Id,MovementId,CatalogItemId,StorageLocationId,SignedQuantity,UnitCode,BalanceAfter) VALUES ({Guid.NewGuid()},{header.Id},{item},{binA},0.5,N'EA',0)"));
            Assert.Equal(547,fractional.Number);
            await using(var tx=await db.Database.BeginTransactionAsync())
            {
                var reservation=new OperationReceipt(StockSqlActor.First,"Stock.Issue.v1",Guid.NewGuid(),new string('A',64));db.OperationReceipts.Add(reservation);await db.SaveChangesAsync();
                var invalid=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.StockMovements (Id,Reference,Type,OperationReceiptId,ActorId,PostedAtUtc,BusinessDate,BusinessReference,Reason,RecipientEmployeeId,RecipientDepartmentId) VALUES ({Guid.NewGuid()},{Guid.NewGuid().ToString()},N'Issue',{reservation.Id},{StockSqlActor.First},{DateTimeOffset.UtcNow},{DateOnly.FromDateTime(DateTime.UtcNow)},N'',N'Synthetic invalid recipients',{employee},{department})"));
                Assert.Equal(547,invalid.Number);await tx.RollbackAsync();db.ChangeTracker.Clear();
            }
            db.Attach(header);db.Entry(header).Property(x=>x.BusinessReference).CurrentValue="Tampered";
            await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
            db.Attach(line);db.Entry(line).State=EntityState.Deleted;await Assert.ThrowsAsync<RuleException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
        }
        await Check(5);
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();var catalog=scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var location=await db.StorageLocations.AsNoTracking().SingleAsync(x=>x.Id==binA);
            Assert.Equal("LocationHoldsStock",(await Assert.ThrowsAsync<RuleException>(()=>catalog.SaveMasterAsync(new(MasterKind.Location,binA,location.Code,location.Name,false,location.WarehouseId,location.RowVersion)))).Code);
            var currentItem=await catalog.ItemAsync(item);
            Assert.Equal("TrackingModelIsLocked",(await Assert.ThrowsAsync<RuleException>(()=>catalog.SaveItemAsync(new(item,currentItem.Code,currentItem.Name,currentItem.CategoryId,TrackingType.Quantity,"M",true,Convert.FromBase64String(currentItem.Version))))).Code);
        }
        // Apply exactly the checked-in permission template to this explicit test target, then impersonate a restricted user.
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            var permissions=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"runtime-permissions.sql"));
            permissions=permissions.Replace("$(TargetDatabase)",sql.InitialCatalog.Replace("'","''"),StringComparison.Ordinal);
            await db.Database.ExecuteSqlRawAsync(permissions);
            await db.Database.ExecuteSqlRawAsync("CREATE USER niawms_permission_fixture WITHOUT LOGIN; ALTER ROLE niawms_runtime ADD MEMBER niawms_permission_fixture;");
            await db.Database.OpenConnectionAsync();
            try
            {
                await db.Database.ExecuteSqlRawAsync("EXECUTE AS USER=N'niawms_permission_fixture';");
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.StockMovements',N'OBJECT',N'UPDATE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.StockMovementLines',N'OBJECT',N'DELETE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(N'dbo.AuditEvents',N'OBJECT',N'UPDATE') AS [Value]").SingleAsync());
                Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'ALTER') AS [Value]").SingleAsync());
                await scope.ServiceProvider.GetRequiredService<IStockService>().ReceiveAsync(Receive(1));
                await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlRawAsync("UPDATE dbo.StockMovements SET Reason=N'forbidden'"));
            }
            finally{await db.Database.ExecuteSqlRawAsync("REVERT;");await db.Database.CloseConnectionAsync();}
        }
        await Check(6);
        // This explicitly named isolated database is retained as evidence; never DROP/reset arbitrary databases.
    }
}
public sealed class StockSqlActor:ICurrentActor
{
    public static readonly Guid First=Guid.Parse("55555555-5555-5555-5555-555555555551"),Second=Guid.Parse("55555555-5555-5555-5555-555555555552");
    public Guid Id {get;set;}=First;
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default)
    {
        var permissions=CatalogPermissions.ForRoles(["WarehouseOperator"]);permissions.UnionWith(StockPermissions.ForRoles(["WarehouseOperator"]));
        return Task.FromResult(new ActorContext(Id,Guid.Parse("66666666-6666-6666-6666-666666666666"),null,permissions,true));
    }
}
public sealed class StockSqlFault:SaveChangesInterceptor
{
    public int Mode {get;set;}
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default)
    {
        if(Mode==1&&eventData.Context!.ChangeTracker.Entries<StockMovement>().Any(e=>e.State==EntityState.Added))
            throw new IOException("Synthetic failure after balance mutation");
        return base.SavingChangesAsync(eventData,result,cancellationToken);
    }
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData,int result,CancellationToken cancellationToken=default)
    {
        if(Mode==2&&eventData.Context!.ChangeTracker.Entries<StockMovement>().Any())
            throw new IOException("Synthetic failure after SQL save before commit");
        return base.SavedChangesAsync(eventData,result,cancellationToken);
    }
}
