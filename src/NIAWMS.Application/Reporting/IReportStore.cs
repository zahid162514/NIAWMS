using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Reporting;

public interface IReportStore
{
    Task<Page<ReportRow>> ReadAsync(ReportQuery query,ReportScope scope);
    Task<int> CountAsync(ReportQuery query,ReportScope scope);
    Task<Reconciliation> ReconcileAsync(DateTimeOffset asOfUtc);
}
