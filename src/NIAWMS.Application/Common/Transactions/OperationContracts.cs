using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Common.Transactions;

public sealed record PostedOperation(Guid MovementId,decimal NewBalance);
public sealed record OperationRequest(Guid ActorId,string Name,Guid Key,string Hash);
public interface IIdempotentExecutor
{
    Task<PostedOperation> ExecuteAsync(OperationRequest request,Func<Guid,Task<PostedOperation>> work);
    Task<OperationResult> ExecuteResultAsync(OperationRequest request,Func<Guid,Task<OperationResult>> work);
}
