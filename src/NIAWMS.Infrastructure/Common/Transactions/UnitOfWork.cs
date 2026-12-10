using NIAWMS.Application.Common.Transactions;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Common.Transactions;

public sealed class UnitOfWork(NiawmsDbContext db) : IUnitOfWork
{
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        try
        {
            var result = await work();
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return result;
        }
        catch(Exception error)
        {
            try { await tx.RollbackAsync(cancellationToken); }
            catch(Exception rollbackError) when((rollbackError is InvalidOperationException or System.Data.Common.DbException)
                && (error is System.Data.Common.DbException or DbUpdateException)) { }
            finally { db.ChangeTracker.Clear(); }
            if(SqlConflict.IsUnique(error,"UX_Custody_OneOpenPerAsset"))throw new RuleException("AssetAlreadyIssued");
            if(SqlConflict.IsUnique(error,"UX_Return_Custody"))throw new RuleException("CustodyAlreadyReturned");
            if(SqlConflict.IsExpected(error)) throw new RuleException("Conflict");
            throw;
        }
    }
}

