using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Reporting;

public interface IReportingQueries
{
    Task<ReportPage> ReadAsync(ReportSearch search);
    Task<Dashboard> DashboardAsync();
    Task<Reconciliation> ReconcileAsync();
}

