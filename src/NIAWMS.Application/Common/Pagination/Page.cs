using NIAWMS.Domain.Catalog;

namespace NIAWMS.Application.Common.Pagination;

public sealed record Page<T>(IReadOnlyList<T> Rows,int Total,int Number,int PageSize=25)
{ public int Pages => Math.Max(1,(int)Math.Ceiling(Total/(double)PageSize)); }
