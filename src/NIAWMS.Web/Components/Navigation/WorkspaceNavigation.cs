using NIAWMS.Application.Custody;
using NIAWMS.Application.Requests;
using NIAWMS.Web.Features.Administration;
using System.Security.Claims;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;



namespace NIAWMS.Web.Components.Navigation;

public sealed record WorkspaceDestination(string Key, string Group, string Label, string Icon,
    string Controller, string Action, string? MobileLabel = null);

// UI visibility only. Application services remain authoritative for access and scope.
public sealed class WorkspaceNavigation
{
    public IReadOnlyList<WorkspaceDestination> Destinations { get; }
    public IReadOnlyList<WorkspaceDestination> Mobile { get; }
    public WorkspaceDestination? Active { get; }
    public string? CurrentKey { get; }
    public string RoleLabel { get; }
    public bool CanFind { get; }
    public bool ShowAccount { get; }
    public bool IsPreview { get; }
    public bool HasMobileActive => Active is { } active && Mobile.Any(x => x.Key == active.Key);
    public WorkspaceDestination? Overview => Destinations.FirstOrDefault(x => x.Key == "overview");

    private WorkspaceNavigation(List<WorkspaceDestination> destinations, List<WorkspaceDestination> mobile,
        string? activeKey, string? currentKey, string roleLabel, bool canFind, bool showAccount, bool preview)
    {
        Destinations = destinations; Mobile = mobile;
        Active = destinations.FirstOrDefault(x => x.Key == activeKey);
        CurrentKey = destinations.Any(x => x.Key == currentKey) ? currentKey : null;
        RoleLabel = roleLabel; CanFind = canFind; ShowAccount = showAccount; IsPreview = preview;
    }

    public bool IsActive(WorkspaceDestination item) => Active?.Key == item.Key;
    public string? AriaCurrent(WorkspaceDestination item) => CurrentKey == item.Key ? "page" : null;

    public static WorkspaceNavigation Create(ClaimsPrincipal user, string? controller, string? action,
        bool preview = false, bool sample = false, string? reportKind = null, bool isGet = true)
    {
        var roles = Roles.All.Where(user.IsInRole).ToArray();
        var catalog = CatalogPermissions.ForRoles(roles).Contains(CatalogPermissions.Read);
        var stock = StockPermissions.ForRoles(roles);
        var requests = RequestPermissions.ForRoles(roles);
        var custody = CustodyPermissions.ForRoles(roles);
        var admin = roles.Contains(Roles.Administrator) && !preview;
        var operate = custody.Contains(CustodyPermissions.Operate);
        var links = new List<WorkspaceDestination>();
        void Add(string key, string group, string label, string icon, string c, string a, string? mobile = null)
            => links.Add(new(key, group, label, icon, c, a, mobile));
        // Sample pages have no actual administrator identity or routes. Keep their shell read-only.
        if (sample && !catalog)
            return new(links, [], null, null, "Read-only sample", false, false, preview);
        Add("overview", "Workspace", catalog ? "Overview" : "Access workspace", "home", catalog ? "Reports" : "Home", "Index", "Home");
        if (catalog)
        {
            if (operate) { Add("issue", "Operations", "Issue equipment", "custody", "Custody", "Approved", "Issue"); Add("return", "Operations", "Find issue / return", "return", "Custody", "Find", "Handover"); }
            if (stock.Contains(StockPermissions.Post)) Add("receive", "Operations", "Receive stock", "receive", "Stock", "Receive");
            if (requests.Contains(RequestPermissions.Create)) Add("new-request", "Operations", "Request equipment", "request", "Requests", "New", "Request");
            if (requests.Contains(RequestPermissions.Decide)) Add("approvals", "Operations", "Department approvals", "review", "Requests", "Queue", "Approvals");
            Add("requests", "Equipment", "Equipment requests", "request", "Requests", "Index", "Requests");
            Add("assets", "Equipment", "Asset register", "assets", "Assets", "Index");
            Add("find", "Equipment", "Find equipment", "find", "Assets", "Find", "Find tag");
            Add("custody", "Equipment", "Equipment custody", "custody", "Custody", "Index", "Custody");
            Add("maintenance", "Equipment", "Maintenance & faults", "service", "Maintenance", "Index");
            if (stock.Contains(StockPermissions.Read))
            {
                Add("stock", "Quantity inventory", "Quantity stock", "catalog", "Stock", "Index");
                Add("movements", "Quantity inventory", "Stock movements", "history", "Stock", "Movements");
                Add("counts", "Quantity inventory", "Physical counts", "count", "StockReview", "Counts");
                Add("adjustments", "Quantity inventory", "Adjustment review", "review", "StockReview", "Adjustments");
            }
            Add("reports", "Reporting", "Reports & history", "report", "Reports", "Table", "Reports");
            Add("catalog", "Setup", "Catalog", "catalog", "Catalog", "Index");
            Add("locations", "Setup", "Categories & locations", "location", "Locations", "Index");
        }
        if (admin)
        {
            Add("accounts", "Administration", "Accounts", "people", "Admin", "Accounts", "Accounts");
            Add("organization", "Administration", "Organization", "people", "Admin", "Organization");
            Add("audit", "Administration", "Security audit", "history", "Admin", "Audit", "Audit");
        }
        var active = Section(controller, action);
        if (controller == "Home" && catalog) active = null; // Home is not the reports dashboard.
        if (active == "new-request" && !links.Any(x => x.Key == active)) active = "requests";
        if (active == "return" && !links.Any(x => x.Key == active)) active = "custody";
        if (active == "issue" && !links.Any(x => x.Key == active)) active = "custody";
        var current = isGet ? links.FirstOrDefault(x => x.Controller == controller && x.Action == action)?.Key : null;
        if (current == "reports" && !string.IsNullOrEmpty(reportKind) && !string.Equals(reportKind, "Assets", StringComparison.OrdinalIgnoreCase) && reportKind != "1") current = null;
        var mobile = new List<WorkspaceDestination>();
        void MobileLink(string key) { var item = links.FirstOrDefault(x => x.Key == key); if (item != null && !mobile.Contains(item)) mobile.Add(item); }
        MobileLink("overview");
        if (catalog)
        {
            // Keep the physical handover paths within one tap for operators.
            // General equipment lookup is also available in the mobile header.
            MobileLink(operate ? "issue" : "find");
            MobileLink(operate ? "return" : requests.Contains(RequestPermissions.Decide) ? "approvals" : requests.Contains(RequestPermissions.Create) ? "requests" : "reports");
        }
        else if (admin) { MobileLink("accounts"); MobileLink("organization"); }
        var roleLabel = sample ? "Read-only sample" : roles.Length == 0 ? "Workspace" : roles.Length == 1 ? IdentityPresentation.Role(roles[0]) : string.Join(" · ", roles.Select(IdentityPresentation.Role));
        return new(links, mobile, active, current, roleLabel, catalog, !preview && user.Identity?.IsAuthenticated == true, preview);
    }

    public static string? Section(string? controller, string? action) => controller switch
    {
        "Home" when action == "Index" => "overview",
        "Reports" => action == "Index" ? "overview" : "reports",
        "Assets" => action is "Find" or "Lookup" ? "find" : "assets",
        "Catalog" => "catalog", "Locations" => "locations",
        "Requests" => action switch { "Queue" => "approvals", "New" => "new-request", _ => "requests" },
        "Custody" => action switch { "Approved" or "Checkout" => "issue", "Find" or "Lookup" or "Return" => "return", _ => "custody" },
        "Stock" => action switch { "Movements" or "Movement" => "movements", "Receive" => "receive", _ => "stock" },
        "StockReview" => action switch { "Counts" or "Count" or "NewCount" or "SubmitCount" or "CancelCount" or "DecideCount" => "counts", "Adjustments" or "Adjustment" or "NewAdjustment" or "DecideAdjustment" => "adjustments", "Transfer" => "stock", _ => null },
        "Maintenance" => "maintenance",
        "Admin" => action switch { "Accounts" or "CreateAccount" or "ChangeAccess" or "IssueReset" or "ResetMfa" => "accounts", "Organization" or "SaveDepartment" or "SaveEmployee" => "organization", "Audit" => "audit", _ => null },
        _ => null
    };
}
