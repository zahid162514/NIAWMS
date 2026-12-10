using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;


using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Reporting;

public enum ReportKind { Assets=1,Assignments=2,Requests=3,Balances=4,Movements=5,Audit=6,AssetHistory=7 }
public enum ReportView { All=1,Available=2,Service=3,Open=4,Overdue=5,Mine=6,Submitted=7,Approved=8,Zero=9,Pending=10 }
public sealed record ReportSearch(ReportKind Kind=ReportKind.Assets,ReportView View=ReportView.All,string? Term=null,int Page=1,int PageSize=25,string Sort="name",DateOnly? From=null,DateOnly? To=null,Guid? AssetId=null);
public sealed record ReportScope(RequestScope Records,bool Stock,bool History,bool OperationalAudit,bool SecurityAudit,bool Reviewer=false,RequestScope? RequestRecords=null)
{public RequestScope Requests=>RequestRecords??Records;}
public sealed record ReportQuery(ReportSearch Search,DateTimeOffset AsOfUtc,DateTimeOffset FromUtc,DateTimeOffset ToUtc);
