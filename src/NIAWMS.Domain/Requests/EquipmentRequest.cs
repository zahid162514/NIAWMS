using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Domain.EquipmentOperations;
public enum RequestState { Draft=1, Submitted=2, Approved=3, Rejected=4, Cancelled=5, Issued=6, Returned=7, Closed=8 }
public sealed class EquipmentRequest
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid RequesterEmployeeId {get;private set;}
    public Guid? DepartmentIdAtSubmission {get;private set;}
    public Guid AssetId {get;private set;}
    public string Purpose {get;private set;}="";
    public DateTimeOffset RequiredFromUtc {get;private set;}
    public DateTimeOffset ExpectedReturnUtc {get;private set;}
    public RequestState State {get;private set;}=RequestState.Draft;
    public DateTimeOffset CreatedAtUtc {get;private set;}
    public DateTimeOffset UpdatedAtUtc {get;private set;}
    public DateTimeOffset? SubmittedAtUtc {get;private set;}
    public DateTimeOffset? DecidedAtUtc {get;private set;}
    public DateTimeOffset? CancelledAtUtc {get;private set;}
    public DateTimeOffset? IssuedAtUtc {get;private set;}
    public DateTimeOffset? ReturnedAtUtc {get;private set;}
    public DateTimeOffset? ClosedAtUtc {get;private set;}
    public string CancellationReason {get;private set;}="";
    public byte[] RowVersion {get;set;}=[];
    private EquipmentRequest(){}
    public EquipmentRequest(Guid requester,Guid asset,string purpose,DateTimeOffset from,DateTimeOffset due,DateTimeOffset now)
    {
        if(requester==Guid.Empty)throw new RuleException("ActiveEmployeeRequired");
        RequesterEmployeeId=requester;CreatedAtUtc=now;Edit(asset,purpose,from,due,now);
    }
    public static string Text(string? value,bool required=true)
    {
        var text=value?.Trim()??"";
        if(text.Length>500||(required&&text.Length==0))throw new RuleException("InvalidRequestText");
        return text;
    }
    public void Expect(byte[] version)=>CatalogRules.RequireVersion(RowVersion,version);
    public void Edit(Guid asset,string purpose,DateTimeOffset from,DateTimeOffset due,DateTimeOffset now)
    {
        if(State!=RequestState.Draft)throw new RuleException("InvalidRequestState");
        if(asset==Guid.Empty)throw new RuleException("InvalidRequestAsset");
        if(from==default||due<=from)throw new RuleException("InvalidRequestDates");
        var text=Text(purpose);AssetId=asset;Purpose=text;RequiredFromUtc=from.ToUniversalTime();ExpectedReturnUtc=due.ToUniversalTime();UpdatedAtUtc=now;
    }
    public void Submit(Guid department,DateTimeOffset now)
    {
        if(State!=RequestState.Draft)throw new RuleException("InvalidRequestState");
        if(department==Guid.Empty)throw new RuleException("ActiveDepartmentRequired");
        if(ExpectedReturnUtc<=now)throw new RuleException("RequestExpired");
        DepartmentIdAtSubmission=department;SubmittedAtUtc=now;UpdatedAtUtc=now;State=RequestState.Submitted;
    }
    public void Decide(bool approve,DateTimeOffset now)
    {
        if(State!=RequestState.Submitted)throw new RuleException("InvalidRequestState");
        if(approve&&ExpectedReturnUtc<=now)throw new RuleException("RequestExpired");
        State=approve?RequestState.Approved:RequestState.Rejected;DecidedAtUtc=now;UpdatedAtUtc=now;
    }
    public void Cancel(string reason,DateTimeOffset now)
    {
        if(State is not (RequestState.Draft or RequestState.Submitted or RequestState.Approved))throw new RuleException("InvalidRequestState");
        CancellationReason=Text(reason);State=RequestState.Cancelled;CancelledAtUtc=now;UpdatedAtUtc=now;
    }
    public void Issue(DateTimeOffset now)
    {
        if(State!=RequestState.Approved)throw new RuleException("InvalidRequestState");
        if(now<RequiredFromUtc)throw new RuleException("RequestNotStarted");
        if(now>=ExpectedReturnUtc)throw new RuleException("RequestExpired");
        State=RequestState.Issued;IssuedAtUtc=now;UpdatedAtUtc=now;
    }
    public void RecordReturn(DateTimeOffset now)
    {
        if(State!=RequestState.Issued)throw new RuleException("InvalidRequestState");
        State=RequestState.Returned;ReturnedAtUtc=now;UpdatedAtUtc=now;
    }
    public void Close(DateTimeOffset now)
    {
        if(State!=RequestState.Returned)throw new RuleException("InvalidRequestState");
        State=RequestState.Closed;ClosedAtUtc=now;UpdatedAtUtc=now;
    }
}
