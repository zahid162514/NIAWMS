using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Transactions;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Inventory;

public sealed class IdempotentExecutor(NiawmsDbContext db,DbContextOptions<NiawmsDbContext> options,IUnitOfWork unit,IClock clock):IIdempotentExecutor
{
    private static OperationResult Replay(OperationReceipt receipt,OperationRequest request)
    {
        if(!string.Equals(receipt.PayloadHash,request.Hash,StringComparison.Ordinal))throw new RuleException("IdempotencyConflict");
        if(receipt.CompletedAtUtc is null || receipt.ResultId is null || (receipt.ResultKind is not ("Request" or "Custody" or "MaintenanceTicket" or "MaintenanceAsset" or "Asset")&&receipt.ResultBalance is null))throw new RuleException("Conflict");
        return new(receipt.ResultId.Value,receipt.ResultBalance,receipt.ResultKind);
    }
    private static Task<OperationReceipt?> Find(NiawmsDbContext context,OperationRequest r)=>context.OperationReceipts.AsNoTracking()
        .SingleOrDefaultAsync(x=>x.ActorId==r.ActorId&&x.OperationName==r.Name&&x.Key==r.Key);
    public async Task<PostedOperation> ExecuteAsync(OperationRequest request,Func<Guid,Task<PostedOperation>> work)
    {
        var result=await ExecuteResultAsync(request,async id=>{var posted=await work(id);return new(posted.MovementId,posted.NewBalance,"Movement");});
        if(result.Kind!="Movement"||result.Balance is null)throw new RuleException("IdempotencyConflict");
        return new(result.Id,result.Balance.Value);
    }
    public async Task<OperationResult> ExecuteResultAsync(OperationRequest request,Func<Guid,Task<OperationResult>> work)
    {
        try{return await ExecuteCore(request,work);}
        catch(Exception error) when(error is System.Data.Common.DbException or TimeoutException)
        {
            // A commit acknowledgement can be lost. Preserve the key and payload at the UI boundary.
            throw new RuleException("PostingOutcomeUnknown");
        }
    }
    private async Task<OperationResult> ExecuteCore(OperationRequest request,Func<Guid,Task<OperationResult>> work)
    {
        var existing=await Find(db,request);
        if(existing is not null)return Replay(existing,request);
        try
        {
            return await unit.ExecuteAsync(async()=>{
                var receipt=new OperationReceipt(request.ActorId,request.Name,request.Key,request.Hash);
                db.OperationReceipts.Add(receipt);
                // Flush the reservation under the same transaction; competing duplicate keys wait here.
                await db.SaveChangesAsync();
                var result=await work(receipt.Id);
                receipt.Complete(result.Id,result.Balance,clock.UtcNow,result.Kind);
                return result;
            });
        }
        catch(RuleException error) when(error.Code=="Conflict")
        {
            // UnitOfWork has rolled back and cleared tracking. Read committed winner in a fresh context.
            // No blind mutation retry: if no completed winner exists, caller receives a retriable conflict.
            await using var fresh=new NiawmsDbContext(options);
            var winner=await Find(fresh,request);
            if(winner is not null)return Replay(winner,request);
            throw;
        }
    }
}



