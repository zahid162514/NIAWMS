using NIAWMS.Web.Components.Navigation;
using System.Security.Claims;
using NIAWMS.Application.Identity;


namespace NIAWMS.Web.Tests;

public sealed class WorkspaceNavigationTests
{
    private static ClaimsPrincipal User(params string[] roles) => new(new ClaimsIdentity(roles.Select(x => new Claim(ClaimTypes.Role,x)),"test"));
    [Theory]
    [InlineData("WarehouseManager", true, true, false, false, "return")]
    [InlineData("WarehouseOperator", true, true, false, false, "return")]
    [InlineData("DepartmentManager", false, true, true, false, "approvals")]
    [InlineData("Employee", false, true, false, false, "requests")]
    [InlineData("Auditor", false, false, false, false, "reports")]
    [InlineData(Roles.Administrator, false, false, false, true, "organization")]
    public void RoleMenuRespectsExistingPermissionFamilies(string role,bool operate,bool request,bool approve,bool admin,string lastMobile)
    {
        var nav=WorkspaceNavigation.Create(User(role),"Home","Index");
        var keys=nav.Destinations.Select(x=>x.Key).ToArray();
        Assert.Equal(operate,keys.Contains("issue")); Assert.Equal(operate,keys.Contains("return")); Assert.Equal(operate,keys.Contains("receive"));
        Assert.Equal(request,keys.Contains("new-request")); Assert.Equal(approve,keys.Contains("approvals")); Assert.Equal(admin,keys.Contains("accounts"));
        Assert.Equal(operate||role=="Auditor",keys.Contains("stock")); Assert.Equal(!admin,nav.CanFind);
        Assert.Equal(lastMobile,nav.Mobile.Last().Key);
        Assert.Equal(operate,nav.Mobile.Any(x=>x.Key=="issue"));
        Assert.Equal(!operate&&!admin,nav.Mobile.Any(x=>x.Key=="find"));
        Assert.InRange(nav.Mobile.Count,1,3); Assert.Equal(keys.Length,keys.Distinct().Count());
        Assert.True(nav.ShowAccount);
    }
    [Theory]
    [InlineData("Reports","Index","overview","overview")]
    [InlineData("Reports","Table","reports","reports")]
    [InlineData("Reports","Reconciliation","reports",null)]
    [InlineData("Assets","Detail","assets",null)]
    [InlineData("Assets","Lookup","find",null)]
    [InlineData("Stock","Movement","movements",null)]
    [InlineData("StockReview","NewCount","counts",null)]
    [InlineData("StockReview","DecideAdjustment","adjustments",null)]
    [InlineData("StockReview","Transfer","stock",null)]
    [InlineData("Custody","Checkout","issue",null)]
    [InlineData("Custody","Return","return",null)]
    public void ParentAndCurrentPageAreDistinct(string controller,string action,string parent,string? current)
    {
        var nav=WorkspaceNavigation.Create(User("WarehouseManager"),controller,action);
        Assert.Equal(parent,nav.Active?.Key); Assert.Equal(current,nav.CurrentKey);
        Assert.Equal(current is null?0:1,nav.Destinations.Count(x=>nav.AriaCurrent(x)=="page"));
    }
    [Fact] public void ReportKindAndPostDoNotClaimCurrentPage()
    {
        Assert.Null(WorkspaceNavigation.Create(User("WarehouseManager"),"Reports","Table",reportKind:"Audit").CurrentKey);
        Assert.Null(WorkspaceNavigation.Create(User("WarehouseManager"),"Stock","Receive",isGet:false).CurrentKey);
        Assert.Null(WorkspaceNavigation.Create(User("WarehouseManager"),"Home","Index").CurrentKey);
    }
    [Fact] public void MultipleRolesUnionAndPreviewDoesNotExposeRealAccountActions()
    {
        var nav=WorkspaceNavigation.Create(User(Roles.Administrator,"WarehouseManager","DepartmentManager"),"Admin","Accounts");
        Assert.Contains(nav.Destinations,x=>x.Key=="accounts"); Assert.Contains(nav.Destinations,x=>x.Key=="approvals"); Assert.Contains(nav.Destinations,x=>x.Key=="issue");
        var preview=WorkspaceNavigation.Create(User(Roles.Administrator,"WarehouseManager"),"Reports","Index",preview:true);
        Assert.False(preview.ShowAccount); Assert.DoesNotContain(preview.Destinations,x=>x.Key=="accounts");
        var sample=WorkspaceNavigation.Create(User(Roles.Administrator),"Admin","Accounts",preview:true,sample:true);
        Assert.Empty(sample.Destinations); Assert.False(sample.ShowAccount);
    }
}
