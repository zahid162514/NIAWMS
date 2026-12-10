using NIAWMS.Web.Features.Dashboard;
using System.Security.Claims;
using NIAWMS.Application.Reporting;


namespace NIAWMS.Web.Tests;

public sealed class DashboardPresentationTests
{
    private static ClaimsPrincipal User(params string[] roles) => new(new ClaimsIdentity(roles.Select(x=>new Claim(ClaimTypes.Role,x)),"test"));
    private static ReportCard Card(ReportKind kind,ReportView view,int count=1)=>new(view.ToString(),count,kind,view,"records");
    [Theory]
    [InlineData("WarehouseManager",true,true,true,false,true)]
    [InlineData("WarehouseOperator",true,true,true,false,false)]
    [InlineData("DepartmentManager",false,false,true,true,false)]
    [InlineData("Employee",false,false,true,false,false)]
    [InlineData("Auditor",false,false,false,false,false)]
    public void ActionsRespectExistingPermissionFamilies(string role,bool handover,bool stock,bool request,bool approve,bool review)
    {
        var tasks=DashboardWorkspace.Create(User(role)).Tasks;
        bool Has(string controller,string action)=>tasks.Any(x=>x.Controller==controller&&x.Action==action);
        Assert.Equal(handover,Has("Custody","Approved"));Assert.Equal(handover,Has("Custody","Find"));
        Assert.Equal(stock,Has("Stock","Receive"));Assert.Equal(stock,Has("Stock","Issue"));
        Assert.Equal(request,Has("Requests","New"));Assert.Equal(approve,Has("Requests","Queue"));
        Assert.Equal(review,Has("StockReview","Adjustments"));Assert.True(Has("Assets","Find"));
    }
    [Fact]public void AllOperationalQueuesAreRetainedEvenWhenEmptyAndSortedByMeaning()
    {
        var summary=new Dashboard(DateTimeOffset.UtcNow,[Card(ReportKind.Assets,ReportView.Available),Card(ReportKind.Requests,ReportView.Approved),Card(ReportKind.Assignments,ReportView.Open),Card(ReportKind.Assignments,ReportView.Overdue,0),Card(ReportKind.Assets,ReportView.Service)],null,null,false,false);
        Assert.Equal(new[]{ReportView.Overdue,ReportView.Approved,ReportView.Service,ReportView.Open},DashboardPresentation.QueueCards(summary).Select(x=>x.View));
        Assert.Equal("oldest",DashboardPresentation.Sort(summary.Cards[3]));
        Assert.Equal("neutral",DashboardPresentation.Tone(summary.Cards[3]));
        Assert.Equal("danger",DashboardPresentation.Tone(Card(ReportKind.Assignments,ReportView.Overdue)));
    }
    [Fact]public void ExactOperationalAndReportRoutesPreserveFilterSemantics()
    {
        var overdue=DashboardPresentation.Destination(Card(ReportKind.Assignments,ReportView.Overdue));
        Assert.Equal("Custody",overdue.Controller);Assert.Equal("true",overdue.Route["overdueOnly"]);
        var pending=DashboardPresentation.Destination(Card(ReportKind.Requests,ReportView.Pending));Assert.Equal("Queue",pending.Action);
        var mine=DashboardPresentation.Destination(Card(ReportKind.Requests,ReportView.Mine));Assert.Equal("true",mine.Route["mine"]);
        var service=DashboardPresentation.Destination(Card(ReportKind.Assets,ReportView.Service));Assert.Equal("Reports",service.Controller);Assert.Equal("Service",service.Route["view"]);
    }
}
