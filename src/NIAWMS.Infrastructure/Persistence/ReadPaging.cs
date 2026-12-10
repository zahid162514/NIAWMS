namespace NIAWMS.Infrastructure.Persistence;

// Callers retain ordering, filtering, validation, count timing and materialization.
// This only composes the existing SQL-side page window; it never executes a query.
internal static class ReadPaging
{
    internal static IQueryable<T> ReadPage<T>(this IQueryable<T> query, int page, int pageSize = 25)
        => query.Skip((page - 1) * pageSize).Take(pageSize);
}
