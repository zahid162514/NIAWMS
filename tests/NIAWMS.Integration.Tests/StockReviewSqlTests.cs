using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Transactions;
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
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Integration.Tests;
// Prepared for Day09. None of these scenarios may be satisfied by a fake provider.
public sealed class StockReviewSqlTests
{
    [Fact]public async Task INT05To07_TransferAtomicity_IndependentReview_StaleAndZeroCount()
    {
        var raw=Environment.GetEnvironmentVariable("NIAWMS_TEST_CONNECTION_STRING")??throw new InvalidOperationException("SQL integration remains deferred until an isolated connection is supplied.");
        var sql=new SqlConnectionStringBuilder(raw);
        if(!sql.InitialCatalog.StartsWith("Niawms_Test_",StringComparison.Ordinal)||sql.InitialCatalog.Length<20
            ||!string.Equals(sql.DataSource,Environment.GetEnvironmentVariable("NIAWMS_TEST_ALLOWED_SERVER"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("An explicitly allowlisted isolated SQL target is required.");
        sql.InitialCatalog+="_StockReviews";
        var commandFault=new ReviewSqlCommandFault();var beforeCommitFault=new StockSqlFault();
        var services=new ServiceCollection();services.AddLogging();
        services.AddNiawms(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:Niawms",sql.ConnectionString}}).Build());
        // One command per entity lets the test fail after one actual SQL balance update, before the other leg.
        services.AddDbContext<NiawmsDbContext>(o=>o.UseSqlServer(sql.ConnectionString,s=>s.MaxBatchSize(1)).AddInterceptors(commandFault,beforeCommitFault));
        services.AddSingleton<IClock>(new ReviewSqlClock(DateTimeOffset.UtcNow));
        services.AddScoped<ReviewSqlActor>();services.AddScoped<ICurrentActor>(s=>s.GetRequiredService<ReviewSqlActor>());
        await using var provider=services.BuildServiceProvider();Guid item,a,b;
        await using(var scope=provider.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<NiawmsDbContext>();
            if(await db.Database.CanConnectAsync())throw new InvalidOperationException("Provide a fresh target; existing databases are never reset.");
            await db.Database.MigrateAsync();
            foreach(var id in new[]{ReviewSqlActor.Operator,ReviewSqlActor.Manager})
                db.Users.Add(new(){Id=id,UserName="synthetic-"+id.ToString("N"),NormalizedUserName=("synthetic-"+id.ToString("N")).ToUpperInvariant()});
            db.Departments.Add(new(){Id=Guid.Parse("99999999-9999-9999-9999-999999999999"),Code="SYNTHETIC",Name="Synthetic recipient department"});
            await db.SaveChangesAsync();
            var catalog=scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var category=await catalog.SaveMasterAsync(new(MasterKind.Category,null,"SUPPLIES","Synthetic supplies",true,null,[]));
            var warehouse=await catalog.SaveMasterAsync(new(MasterKind.Warehouse,null,"MAIN","Main",true,null,[]));
            a=await catalog.SaveMasterAsync(new(MasterKind.Location,null,"A","A",true,warehouse,[]));
            b=await catalog.SaveMasterAsync(new(MasterKind.Location,null,"B","B",true,warehouse,[]));
            item=await catalog.SaveItemAsync(new(null,"CABLE","Synthetic cable",category,TrackingType.Quantity,"EA",true,[]));
        }
        async Task<T> Run<T>(bool manager,Func<IServiceProvider,Task<T>> work)
        {
            await using var scope=provider.CreateAsyncScope();scope.ServiceProvider.GetRequiredService<ReviewSqlActor>().IsManager=manager;
            return await work(scope.ServiceProvider);
        }
        async Task<PostedOperation> Receive(Guid bin,decimal q)=>await Run(false,s=>s.GetRequiredService<IStockService>().ReceiveAsync(
            new(item,bin,q,"Synthetic receipt",DateOnly.FromDateTime(s.GetRequiredService<IClock>().UtcNow.UtcDateTime.AddHours(6)),Guid.NewGuid())));
        async Task<PostedOperation> Transfer(TransferStockCommand c)=>await Run(false,s=>s.GetRequiredService<IStockReviewService>().TransferAsync(c));
        async Task<InventoryCount> Submitted(Guid bin,decimal observed)
        {
            var opened=await Run(false,s=>s.GetRequiredService<IStockReviewService>().OpenCountAsync(new(item,bin,Guid.NewGuid())));
            var count=await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().InventoryCounts.AsNoTracking().SingleAsync(x=>x.Id==opened.Id));
            await Run(false,s=>s.GetRequiredService<IStockReviewService>().SubmitCountAsync(new(count.Id,observed,"Synthetic physical observation",count.RowVersion,Guid.NewGuid())));
            return await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().InventoryCounts.AsNoTracking().SingleAsync(x=>x.Id==count.Id));
        }
        async Task<OperationResult> Approve(InventoryCount count,Guid? key=null)=>await Run(true,s=>s.GetRequiredService<IStockReviewService>()
            .DecideCountAsync(new(count.Id,count.RowVersion,true,"Independent fixture review",key??Guid.NewGuid())));
        async Task Reconcile()
        {
            await Run(false,async s=>{
                var db=s.GetRequiredService<NiawmsDbContext>();
                foreach(var balance in await db.StockBalances.AsNoTracking().ToListAsync())
                    Assert.Equal(balance.Quantity,await db.StockMovementLines.Where(l=>l.CatalogItemId==balance.CatalogItemId&&l.StorageLocationId==balance.StorageLocationId).SumAsync(l=>l.SignedQuantity));
                Assert.False(await db.OperationReceipts.AnyAsync(r=>r.CompletedAtUtc==null));return true;
            });
        }
        async Task<decimal> Quantity(Guid bin)=>await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().StockBalances.Where(x=>x.CatalogItemId==item&&x.StorageLocationId==bin).Select(x=>x.Quantity).SingleAsync());
        await Receive(a,100);
        // Provision zero B through the real count command so both transfer legs are SQL UPDATEs.
        await Run(false,s=>s.GetRequiredService<IStockReviewService>().OpenCountAsync(new(item,b,Guid.NewGuid())));
        var transfer=new TransferStockCommand(item,a,b,30,"Replenish B",null,Guid.NewGuid());
        commandFault.FailAfterBalanceUpdate=true;var commandError=await Assert.ThrowsAsync<DbUpdateException>(()=>Transfer(transfer));Assert.IsType<IOException>(commandError.InnerException);commandFault.FailAfterBalanceUpdate=false;
        Assert.Equal(100,await Quantity(a));
        Assert.Equal(0,await Quantity(b));await Reconcile();
        var moved=await Transfer(transfer);Assert.Equal(moved,await Transfer(transfer));Assert.Equal(70,await Quantity(a));Assert.Equal(30,await Quantity(b));
        var repeatStart=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var duplicate=transfer with{Quantity=1,OperationKey=Guid.NewGuid()};
        var r1=Task.Run(async()=>{await repeatStart.Task;return await Transfer(duplicate);});var r2=Task.Run(async()=>{await repeatStart.Task;return await Transfer(duplicate);});
        repeatStart.SetResult();var repeated=await Task.WhenAll(r1,r2);Assert.Equal(repeated[0],repeated[1]);await Reconcile();
        // Move one back with an explicit link; no old movement is changed.
        await Transfer(new(item,b,a,1,"Compensate duplicate fixture transfer",repeated[0].MovementId,Guid.NewGuid()));
        // INT06 exact acceptance sequence: A=70, B=30; issue five, count 23 and approve -2.
        await Run(false,s=>s.GetRequiredService<IStockService>().IssueAsync(new(item,b,5,null,Guid.Parse("99999999-9999-9999-9999-999999999999"),"Synthetic issue",Guid.NewGuid())));
        var counted=await Submitted(b,23);
        var ownReview=await Assert.ThrowsAsync<RuleException>(()=>Run(false,s=>s.GetRequiredService<IStockReviewService>().DecideCountAsync(new(counted.Id,counted.RowVersion,true,"Wrong role",Guid.NewGuid()))));
        Assert.Equal("Forbidden",ownReview.Code);
        await Approve(counted);Assert.Equal(23,await Quantity(b));await Reconcile();
        // A real SQL rowversion change invalidates a count even after quantity is restored.
        var stale=await Submitted(b,23);await Transfer(new(item,b,a,1,"Temporary movement",null,Guid.NewGuid()));await Transfer(new(item,a,b,1,"Restore quantity",null,Guid.NewGuid()));
        Assert.Equal(23,await Quantity(b));Assert.Equal("StaleSnapshot",(await Assert.ThrowsAsync<RuleException>(()=>Approve(stale))).Code);
        Assert.Equal(ReviewState.Submitted,await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().InventoryCounts.Where(x=>x.Id==stale.Id).Select(x=>x.State).SingleAsync()));
        // Frozen UTC clock: this proves zero count forces UPDATE even when UpdatedAtUtc stays unchanged.
        var zero=await Submitted(b,23);var other=await Submitted(b,23);
        var old=await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().StockBalances.AsNoTracking().SingleAsync(x=>x.CatalogItemId==item&&x.StorageLocationId==b));
        var zeroKey=Guid.NewGuid();var zeroResult=await Approve(zero,zeroKey);Assert.Equal(zeroResult,await Approve(zero,zeroKey));
        var after=await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().StockBalances.AsNoTracking().SingleAsync(x=>x.CatalogItemId==item&&x.StorageLocationId==b));
        Assert.Equal(old.Quantity,after.Quantity);Assert.Equal(old.UpdatedAtUtc,after.UpdatedAtUtc);Assert.NotEqual(old.RowVersion,after.RowVersion);
        Assert.False(await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().StockMovements.AnyAsync(x=>x.CountId==zero.Id)));
        await Assert.ThrowsAsync<RuleException>(()=>Approve(other));await Reconcile();
        // Two separately keyed transfers cannot overspend; start outside transaction-held guards.
        var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Compete()
        {
            await start.Task;try{await Transfer(new(item,b,a,20,"Competing transfer",null,Guid.NewGuid()));return true;}
            catch(RuleException e)when(e.Code is "Conflict" or "InsufficientStock"){return false;}
        }
        var t1=Task.Run(Compete);var t2=Task.Run(Compete);start.SetResult();Assert.Single(await Task.WhenAll(t1,t2),x=>x);Assert.Equal(3,await Quantity(b));await Reconcile();
        var proposal=await Run(false,s=>s.GetRequiredService<IStockReviewService>().SubmitAdjustmentAsync(new(item,b,-100,"Negative-stock rejection",null,Guid.NewGuid())));
        var p=await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().AdjustmentProposals.AsNoTracking().SingleAsync(x=>x.Id==proposal.Id));
        await Assert.ThrowsAsync<RuleException>(()=>Run(true,s=>s.GetRequiredService<IStockReviewService>().DecideAdjustmentAsync(new(p.Id,p.RowVersion,true,"Unsafe approval",Guid.NewGuid()))));
        Assert.Equal(ReviewState.Submitted,await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().AdjustmentProposals.Where(x=>x.Id==p.Id).Select(x=>x.State).SingleAsync()));
        // Database rejects self-review even when raw SQL bypasses application checks.
        await Run(false,async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();
            var selfCount=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.InventoryCounts SET State=N'Posted',ReviewerId=CounterId,DecidedAtUtc={DateTimeOffset.UtcNow},DecisionReason=N'forged' WHERE Id={stale.Id}"));Assert.Equal(547,selfCount.Number);
            var selfProposal=await Assert.ThrowsAsync<SqlException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.AdjustmentProposals SET State=N'Posted',ReviewerId=ProposerId,DecidedAtUtc={DateTimeOffset.UtcNow},DecisionReason=N'forged' WHERE Id={p.Id}"));Assert.Equal(547,selfProposal.Number);
            // Direct duplicate CountId also fails its filtered unique index.
            await using var tx=await db.Database.BeginTransactionAsync();
            var reservation=new OperationReceipt(ReviewSqlActor.Manager,"Fixture.DuplicateCount",Guid.NewGuid(),new string('A',64));db.OperationReceipts.Add(reservation);await db.SaveChangesAsync();
            db.StockMovements.Add(StockMovement.Adjustment(reservation.Id,ReviewSqlActor.Manager,DateTimeOffset.UtcNow,item,b,1,"EA",4,"Duplicate link",counted.Id,null));
            var duplicateError=await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());
            Assert.Contains(((SqlException)duplicateError.InnerException!).Number,new[]{2601,2627});await tx.RollbackAsync();return true;
        });
        // Cancellation races with review: exactly one state transition succeeds.
        var contested=await Submitted(b,3);var decisionStart=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Decision(bool cancel)
        {
            await decisionStart.Task;
            try
            {
                if(cancel)await Run(false,s=>s.GetRequiredService<IStockReviewService>().CancelCountAsync(new(contested.Id,contested.RowVersion,"Recount",Guid.NewGuid())));
                else await Approve(contested);
                return true;
            }
            catch(RuleException e)when(e.Code is "Conflict" or "InvalidReviewState"){return false;}
        }
        var cancelTask=Task.Run(()=>Decision(true));var approveTask=Task.Run(()=>Decision(false));decisionStart.SetResult();
        Assert.Single(await Task.WhenAll(cancelTask,approveTask),x=>x);await Reconcile();
        // Failure after SQL save rolls back count decision, receipt, audit and any signed correction.
        var fail=await Submitted(b,2);beforeCommitFault.Mode=2;await Assert.ThrowsAsync<IOException>(()=>Approve(fail));beforeCommitFault.Mode=0;
        Assert.Equal(ReviewState.Submitted,await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().InventoryCounts.Where(x=>x.Id==fail.Id).Select(x=>x.State).SingleAsync()));
        await Approve(fail);Assert.Equal(2,await Quantity(b));await Reconcile();
        var positive=await Run(false,s=>s.GetRequiredService<IStockReviewService>().SubmitAdjustmentAsync(new(item,b,1,"Positive independent correction",null,Guid.NewGuid())));
        var positiveFacts=await Run(false,s=>s.GetRequiredService<NiawmsDbContext>().AdjustmentProposals.AsNoTracking().SingleAsync(x=>x.Id==positive.Id));
        await Run(true,s=>s.GetRequiredService<IStockReviewService>().DecideAdjustmentAsync(new(positive.Id,positiveFacts.RowVersion,true,"Verified",Guid.NewGuid())));
        await Run(false,async s=>{
            var db=s.GetRequiredService<NiawmsDbContext>();await using var tx=await db.Database.BeginTransactionAsync();
            var reservation=new OperationReceipt(ReviewSqlActor.Manager,"Fixture.DuplicateAdjustment",Guid.NewGuid(),new string('A',64));db.OperationReceipts.Add(reservation);await db.SaveChangesAsync();
            db.StockMovements.Add(StockMovement.Adjustment(reservation.Id,ReviewSqlActor.Manager,DateTimeOffset.UtcNow,item,b,1,"EA",4,"Duplicate proposal link",null,positive.Id));
            var error=await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());
            Assert.Contains(((SqlException)error.InnerException!).Number,new[]{2601,2627});await tx.RollbackAsync();return true;
        });
        await Reconcile();
        // Retain the explicit isolated database for evidence; never reset/drop an unknown database.
    }
}
public sealed class ReviewSqlActor:ICurrentActor
{
    public static readonly Guid Operator=Guid.Parse("77777777-7777-7777-7777-777777777771"),Manager=Guid.Parse("77777777-7777-7777-7777-777777777772");
    public bool IsManager {get;set;}
    public Task<ActorContext> RequireAsync(CancellationToken cancellationToken=default)
    {
        var role=IsManager?"WarehouseManager":"WarehouseOperator";var permissions=CatalogPermissions.ForRoles([role]);permissions.UnionWith(StockPermissions.ForRoles([role]));
        return Task.FromResult(new ActorContext(IsManager?Manager:Operator,Guid.Parse("88888888-8888-8888-8888-888888888888"),null,permissions,true));
    }
}
public sealed class ReviewSqlClock(DateTimeOffset time):IClock {public DateTimeOffset UtcNow=>time;}
public sealed class ReviewSqlCommandFault:DbCommandInterceptor
{
    public bool FailAfterBalanceUpdate {get;set;}
    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,CommandExecutedEventData eventData,DbDataReader result,CancellationToken cancellationToken=default)
    {
        if(FailAfterBalanceUpdate&&command.CommandText.Contains("UPDATE [StockBalances]",StringComparison.Ordinal))
        {
            FailAfterBalanceUpdate=false;await result.DisposeAsync();throw new IOException("Synthetic failure after first SQL transfer leg");
        }
        return await base.ReaderExecutedAsync(command,eventData,result,cancellationToken);
    }
}


