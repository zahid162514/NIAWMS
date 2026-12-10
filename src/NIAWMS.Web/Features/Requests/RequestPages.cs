using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Requests;
using NIAWMS.Web.Features.Inventory;
using System.Globalization;
using NIAWMS.Application.Catalog;

using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
using NIAWMS.Web.Controllers;
namespace NIAWMS.Web.Features.Requests;
public sealed record RequestsPage(Page<RequestRow> Data,RequestSearch Search);
public sealed record RequestDraftPage(RequestDraftInput Input,Page<RequestAsset> Assets,string? Term,string? SelectedAsset,bool SearchUnavailable=false);
public sealed record RequestDetailPage(RequestDetails Data,RequestActionInput? Failed=null,string? Action=null,string? Receipt=null);
public sealed record RequestEditor(Guid Id,string Action,RequestActionInput Input,string Prefix,bool Invalid=false);
public sealed record RequestRetry(string Action,Guid? Id,RequestDraftInput? Draft,RequestActionInput? Input);
public sealed record RequestProgressStep(string Label,string Kind,string Mark,string Description);
public static class RequestPresentation
{
    public static string State(RequestState state)=>state==RequestState.Approved?"Approved — awaiting issue":state.ToString();
    public static string Tone(RequestState state)=>state switch
    {
        RequestState.Approved or RequestState.Closed or RequestState.Returned=>"status--success",
        RequestState.Submitted or RequestState.Issued=>"status--warning",
        RequestState.Rejected=>"status--danger",_=>""
    };
    public static string Next(RequestState state)=>state switch
    {
        RequestState.Draft=>"Review and submit the saved draft when ready.",
        RequestState.Submitted=>"An independent department manager must make a decision.",
        RequestState.Approved=>"Warehouse staff must verify equipment at physical handover. Approval is not a reservation.",
        RequestState.Rejected=>"The request was rejected. A new request is required if equipment is still needed.",
        RequestState.Cancelled=>"The requester cancelled this request before handover.",
        RequestState.Issued=>"Equipment has been issued. Follow the expected return schedule.",
        RequestState.Returned=>"Physical return has been recorded; check custody history for inspection details.",
        RequestState.Closed=>"The request lifecycle is closed.",_=>"Review the current request record."
    };
    public static string ActionLabel(string? action,bool? approve)=>action switch
    {
        "Save"=>"Save draft","Submit"=>"Submit request","Cancel"=>"Cancel request",
        "Decide"=>approve==true?"Approve request":approve==false?"Reject request":"Record decision",_=>"Request operation"
    };
    public static string Duration(DateTimeOffset from,DateTimeOffset due)
    {
        var span=due-from;
        return span<=TimeSpan.Zero?"Check dates":$"{(span.Days>0?$"{span.Days}d ":"")}{span.Hours}h {span.Minutes}m";
    }
    public static IReadOnlyList<RequestProgressStep> Progress(EquipmentRequest r)
    {
        var terminal=r.State is RequestState.Rejected or RequestState.Cancelled;
        var approval=r.State is RequestState.Approved or RequestState.Issued or RequestState.Returned or RequestState.Closed
            || r.State==RequestState.Cancelled && r.DecidedAtUtc.HasValue;
        var stages=new (string Label,bool Done,string Description)[]{
            ("Draft",true,"Request created"),("Submitted",r.SubmittedAtUtc.HasValue,"Facts frozen"),
            ("Approved",approval,"Independent decision"),("Issued",r.IssuedAtUtc.HasValue,"Physical handover"),
            ("Returned",r.ReturnedAtUtc.HasValue,"Physical return"),("Closed",r.ClosedAtUtc.HasValue,"Lifecycle complete")};
        var result=new List<RequestProgressStep>();
        for(var n=0;n<stages.Length;n++)
        {
            var stage=stages[n];
            if(terminal&&!stage.Done){result.Add(new(State(r.State),"current","!",r.State==RequestState.Rejected?"Decision recorded":"Request cancelled"));break;}
            var current=!terminal&&stage.Label==r.State.ToString();
            result.Add(new(stage.Label,current?"current":stage.Done?"done":"future",current?"●":stage.Done?"✓":(n+1).ToString(),stage.Description));
        }
        return result;
    }
    public static string Local(DateTimeOffset time)=>time.ToOffset(TimeSpan.FromHours(6)).ToString("dd MMM yyyy HH:mm",CultureInfo.InvariantCulture);
    public static string InputTime(DateTimeOffset time)=>time.ToOffset(TimeSpan.FromHours(6)).ToString("yyyy-MM-ddTHH:mm",CultureInfo.InvariantCulture);
    public static DateTimeOffset Parse(string value)
    {
        if(!DateTime.TryParseExact(value,"yyyy-MM-ddTHH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var time))throw new RuleException("InvalidRequestDates");
        return new DateTimeOffset(DateTime.SpecifyKind(time,DateTimeKind.Unspecified),TimeSpan.FromHours(6)).ToUniversalTime();
    }
    public static string Error(string code)=>code switch
    {
        "InvalidRequestDates"=>"Enter both dates in Asia/Dhaka time. Expected return must be after the required start.",
        "RequestExpired"=>"The expected return time has passed. Create or edit a draft with future dates before submitting.",
        "InvalidRequestText"=>"Enter a purpose or required reason using 1–500 characters.",
        "InvalidRequestAsset"=>"Choose an active, in-service serialized asset from an active catalog and category.",
        "InvalidRequestState"=>"This request has changed state. Reload the latest record before another action.",
        "SelfApprovalForbidden"=>"A different department manager must review your request, even if you hold more than one role.",
        "ActiveDepartmentRequired" or "ActiveEmployeeRequired"=>"An active employee and department link are required. Contact your administrator.",
        _=>StockPresentation.Error(code)
    };
}
