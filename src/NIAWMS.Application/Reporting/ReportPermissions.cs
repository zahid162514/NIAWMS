using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Reporting;

public static class ReportPermissions
{
    public const string Audit="Reports.OperationalAudit";
    public static HashSet<string> ForRoles(IEnumerable<string> roles)=>roles.Any(r=>r is "WarehouseManager" or "Auditor")?[Audit]:[];
}
