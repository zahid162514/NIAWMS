using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Reporting;

// Only the authorized projection leaves persistence; no personnel identifiers in availability rows.
public sealed class ReportRow
{
    public Guid Id {get;init;}
    public Guid TieId {get;init;}
    public string Title {get;init;}="";
    public string Detail {get;init;}="";
    public string Status {get;init;}="";
    public decimal? Quantity {get;init;}
    public string? Unit {get;init;}
    public DateTimeOffset? AtUtc {get;init;}
    public Guid? ActorId {get;init;}
    public Guid? RecordId {get;init;}
    public string? RecordType {get;init;}
    public string? Reason {get;init;}
}
public sealed record ReportPage(ReportQuery Query,Page<ReportRow> Data);
public sealed record ReportCard(string Label,int Count,ReportKind Kind,ReportView View,string Unit);
public sealed record Dashboard(DateTimeOffset AsOfUtc,IReadOnlyList<ReportCard> Cards,int? StockPairs,int? ZeroStockPairs,bool CanAudit,bool CanReconcile);
public sealed record Reconciliation(DateTimeOffset AsOfUtc,int BalanceMismatches,int DuplicateOpenCustody,int CheckoutMismatches,int TransferMismatches)
{public bool IsClean=>BalanceMismatches+DuplicateOpenCustody+CheckoutMismatches+TransferMismatches==0;}
