using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Application.Inventory;

public static class StockPayload
{
    // Fixed-order JSON string array prevents separator ambiguity; numbers/dates are culture independent.
    public static string Hash(params string?[] fields)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(fields))));
    public static string Number(decimal value)=>value.ToString("0.###",CultureInfo.InvariantCulture);

    internal static void RequireKey(Guid key)
    {
        if (key == Guid.Empty) throw new RuleException("InvalidOperationKey");
    }

    internal static OperationRequest CreateRequest(ActorContext actor, string name, Guid key, params string?[] fields)
    {
        RequireKey(key);
        return new(actor.UserId, name, key, Hash(fields));
    }
}
public sealed class StockService(IStockStore store,IStockPostingService posting,IIdempotentExecutor executor,ICurrentActor current,IClock clock):IStockService
{
    private async Task<ActorContext> Authorize(bool write=false)
    {var actor=await current.RequireAsync();StockPermissions.Require(actor,write);return actor;}
    public async Task<Page<StockRow>> BalancesAsync(StockSearch search)
    {
        await Authorize();return await store.BalancesAsync(search with{Term=StockMovement.Text(search.Term,100,false),Page=Math.Clamp(search.Page,1,10000)});
    }
    public async Task<Page<MovementRow>> MovementsAsync(MovementSearch search)
    {await Authorize();return await store.MovementsAsync(search with{Page=Math.Clamp(search.Page,1,10000)});}
    public async Task<MovementDetails> MovementAsync(Guid id)
    {await Authorize();return await store.MovementAsync(id)??throw new RuleException("NotFound");}
    public async Task<StockLookups> LookupsAsync(bool forPosting=false)
    {
        var actor=await Authorize(forPosting);var data=await store.LookupsAsync();
        // Recipient identities are only needed by authorized posting forms.
        var canPost=actor.Permissions.Contains(StockPermissions.Post)&&actor.MfaSatisfied;
        return data with{CanPost=canPost,Employees=forPosting?data.Employees:[],Departments=forPosting?data.Departments:[]};
    }
    public async Task<StockTarget> TargetAsync(Guid itemId,Guid locationId)
    {await Authorize(true);return await store.TargetAsync(itemId,locationId)??throw new RuleException("InvalidStockTarget");}
    public async Task<PostedOperation> ReceiveAsync(ReceiveStockCommand command)
    {
        var actor=await Authorize(true);StockPayload.RequireKey(command.OperationKey);
        StockQuantity.Require(command.Quantity,"M");var reference=StockMovement.Text(command.Reference,100);
        var today=DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddHours(6));
        if(command.BusinessDate==default || command.BusinessDate>today)throw new RuleException("InvalidBusinessDate");
        var hash=StockPayload.Hash("receive-v1",command.ItemId.ToString("D"),command.LocationId.ToString("D"),
            StockPayload.Number(command.Quantity),reference,command.BusinessDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
        return await executor.ExecuteAsync(new(actor.UserId,"Stock.Receive.v1",command.OperationKey,hash),
            id=>posting.PostAsync(id,actor,StockMovementType.Receipt,command.ItemId,command.LocationId,command.Quantity,command.BusinessDate,reference,"",null,null));
    }
    public async Task<PostedOperation> IssueAsync(IssueStockCommand command)
    {
        var actor=await Authorize(true);StockPayload.RequireKey(command.OperationKey);StockQuantity.Require(command.Quantity,"M");
        if((command.RecipientEmployeeId is null)==(command.RecipientDepartmentId is null)
            || command.RecipientEmployeeId==Guid.Empty || command.RecipientDepartmentId==Guid.Empty)throw new RuleException("RecipientRequired");
        var reason=StockMovement.Text(command.Reason,500);
        var hash=StockPayload.Hash("issue-v1",command.ItemId.ToString("D"),command.LocationId.ToString("D"),StockPayload.Number(command.Quantity),
            command.RecipientEmployeeId?.ToString("D"),command.RecipientDepartmentId?.ToString("D"),reason);
        return await executor.ExecuteAsync(new(actor.UserId,"Stock.Issue.v1",command.OperationKey,hash),
            id=>posting.PostAsync(id,actor,StockMovementType.Issue,command.ItemId,command.LocationId,command.Quantity,
                DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddHours(6)),"",reason,command.RecipientEmployeeId,command.RecipientDepartmentId));
    }
}
// Only this application service mutates balances; the executor owns its transaction.
public sealed partial class StockPostingService(IStockStore store,ICatalogStore catalog,IReferenceGuard guard,IAuditWriter audit,IClock clock,IStockReviewStore reviews):IStockPostingService
{
    public async Task<PostedOperation> PostAsync(Guid receiptId,ActorContext actor,StockMovementType type,Guid itemId,Guid locationId,
        decimal quantity,DateOnly businessDate,string reference,string reason,Guid? employeeId,Guid? departmentId)
    {
        StockPermissions.Require(actor,true);
        var item = await Prepare(itemId, locationId);
        if(type==StockMovementType.Issue && !await store.RecipientActiveAsync(employeeId,departmentId))throw new RuleException("ActiveRecipientRequired");
        StockQuantity.Require(quantity,item.UnitCode);
        var balance=await store.BalanceAsync(itemId,locationId);
        if(balance is null){balance=new(itemId,locationId);store.Add(balance);}
        var now=clock.UtcNow;
        var delta=type==StockMovementType.Receipt?quantity:-quantity;
        balance.ApplyDelta(delta,item.UnitCode,now);
        var movement=new StockMovement(type,receiptId,actor.UserId,now,businessDate,reference,reason,employeeId,departmentId,
            itemId,locationId,delta,item.UnitCode,balance.Quantity);
        store.Add(movement);audit.Stage(actor.UserId,type==StockMovementType.Receipt?"StockReceived":"StockIssued","StockMovement",movement.Id,
            type==StockMovementType.Issue?reason:reference);
        return new(movement.Id,balance.Quantity);
    }
}

