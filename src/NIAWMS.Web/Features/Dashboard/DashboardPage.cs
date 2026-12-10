using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using System.Security.Claims;
using NIAWMS.Application.Reporting;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Application.Maintenance;
using NIAWMS.Application.Catalog;



namespace NIAWMS.Web.Features.Dashboard;

// All counts and records come from the existing authorized reporting queries.
public sealed record DashboardPage(NIAWMS.Application.Reporting.Dashboard Summary, IReadOnlyList<DashboardQueue> Queues, ReportPage? Stock, DashboardWorkspace Workspace);
public sealed record DashboardQueue(ReportCard Card, ReportPage Page);
public sealed record DashboardTask(string Label, string Description, string Icon, string Controller, string Action);
public sealed record DashboardWorkspace(string Label, string Description, IReadOnlyList<DashboardTask> Tasks)
{
    public static DashboardWorkspace Create(ClaimsPrincipal user)
    {
        var roles = Roles.All.Where(user.IsInRole).ToArray();
        var stock = StockPermissions.ForRoles(roles);
        var request = RequestPermissions.ForRoles(roles);
        var custody = CustodyPermissions.ForRoles(roles);
        var maintenance = MaintenancePermissions.ForRoles(roles);
        var catalog = CatalogPermissions.ForRoles(roles);
        var tasks = new List<DashboardTask>();
        void Add(string label,string description,string icon,string controller,string action) => tasks.Add(new(label,description,icon,controller,action));
        var label = user.IsInRole("WarehouseManager") ? "Warehouse management" : user.IsInRole("WarehouseOperator") ? "Warehouse operations" : user.IsInRole("DepartmentManager") ? "Department approvals" : user.IsInRole("Employee") ? "My equipment" : user.IsInRole("Auditor") ? "Audit & oversight" : "Workspace";
        var description = label switch {
            "Warehouse management" => "Monitor handovers, overdue equipment, service exceptions and stock review.",
            "Warehouse operations" => "Issue and receive equipment, post stock and follow physical counts.",
            "Department approvals" => "Review eligible department requests and follow equipment in your scope.",
            "My equipment" => "Find equipment, follow your requests and check return dates.",
            "Audit & oversight" => "Review inventory, custody and operational evidence without posting transactions.",
            _ => "Review records within your assigned access."
        };
        if(custody.Contains(CustodyPermissions.Operate)) {
            Add("Issue equipment","Open approved requests","custody","Custody","Approved");
            Add("Accept return","Find the equipment tag","return","Custody","Find");
        }
        if(request.Contains(RequestPermissions.Decide)) Add("Review department requests","Open your approval queue","review","Requests","Queue");
        if(stock.Contains(StockPermissions.Post)) {
            Add("Receive stock","Record incoming supplies","receive","Stock","Receive");
            Add("Issue stock","Record outgoing supplies","catalog","Stock","Issue");
        }
        if(stock.Contains(StockPermissions.Review)) {
            Add("Review adjustments","Inspect stock corrections","review","StockReview","Adjustments");
            Add("Review physical counts","Inspect count submissions","count","StockReview","Counts");
        } else if(stock.Contains(StockPermissions.Post)) Add("Physical counts","Open or follow a count","count","StockReview","Counts");
        if(request.Contains(RequestPermissions.Create)) Add("Request equipment","Start a new request","request","Requests","New");
        if(catalog.Contains(CatalogPermissions.Read)) Add("Find equipment","Search by asset tag","find","Assets","Find");
        if(maintenance.Contains(MaintenancePermissions.Read)) Add("Maintenance & faults","Open service records","service","Maintenance","Index");
        if(stock.Contains(StockPermissions.Read) && !stock.Contains(StockPermissions.Post)) Add("Review stock","Browse item balances","catalog","Stock","Index");
        if(user.IsInRole("Auditor")) Add("Review custody","Inspect custody records","history","Custody","Index");
        return new(label,description,tasks);
    }
}

public static class DashboardPresentation
{
    // Overdue is urgent; approved does not imply the item is ready to issue.
    public static int Priority(ReportCard card) => card.View switch {
        ReportView.Overdue => 0, ReportView.Pending => 1, ReportView.Approved => 2,
        ReportView.Service => 3, ReportView.Open => 4, ReportView.Mine => 5, _ => 6
    };
    public static IEnumerable<ReportCard> QueueCards(NIAWMS.Application.Reporting.Dashboard summary) => summary.Cards
        .Where(c => c.View is ReportView.Overdue or ReportView.Pending or ReportView.Approved or ReportView.Service or ReportView.Open or ReportView.Mine)
        .OrderBy(Priority);
    public static string Sort(ReportCard card) => card.Kind == ReportKind.Assignments || card.View == ReportView.Pending ? "oldest" : "newest";
    public static string Tone(ReportCard card) => card.Count <= 0 ? "neutral" : card.View switch {
        ReportView.Overdue => "danger", ReportView.Pending or ReportView.Service => "warning", ReportView.Approved => "action", _ => "neutral"
    };
    public static string Hint(ReportCard card) => card.View switch {
        ReportView.Overdue => "Past the expected return time",
        ReportView.Pending => "Eligible for your independent review",
        ReportView.Approved => "Approval is not a reservation",
        ReportView.Service => "Service status or open fault",
        ReportView.Open => "Physical return not yet recorded",
        ReportView.Mine => "Requests in your name, all states",
        ReportView.Available => "Current availability, not a reservation",
        _ => "Active records within scope"
    };
    public static string Empty(ReportCard card) => card.View switch {
        ReportView.Overdue => "No overdue custody in this view.",
        ReportView.Pending => "No department requests awaiting your review.",
        ReportView.Approved => "No approved requests awaiting issue.",
        ReportView.Service => "No equipment service exceptions in this view.",
        ReportView.Open => "No open custody in this view.",
        ReportView.Mine => "No requests in your name yet.",
        _ => "No records in this view."
    };
    public static string DateLabel(ReportKind kind) => kind switch {
        ReportKind.Assignments => "Due", ReportKind.Requests => "Created", _ => "Updated"
    };
    // Exact filtered report links are used where operational views have no equivalent filter.
    public static (string Controller,string Action,Dictionary<string,string> Route) Destination(ReportCard card) => card.View switch {
        ReportView.Overdue => ("Custody","Index",new(){{"overdueOnly","true"}}),
        ReportView.Open => ("Custody","Index",new()),
        ReportView.Pending => ("Requests","Queue",new()),
        ReportView.Mine => ("Requests","Index",new(){{"mine","true"}}),
        _ => ("Reports","Table",new(){{"kind",card.Kind.ToString()},{"view",card.View.ToString()},{"sort",Sort(card)}})
    };
}
