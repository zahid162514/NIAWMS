namespace NIAWMS.Application.Common.Transactions;

public interface IUnitOfWork { Task<T> ExecuteAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default); }
