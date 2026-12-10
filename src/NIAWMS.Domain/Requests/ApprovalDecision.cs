using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.EquipmentOperations;
public sealed class ApprovalDecision
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid RequestId {get;private set;}
    public Guid RequesterEmployeeId {get;private set;}
    public Guid ReviewerEmployeeId {get;private set;}
    public Guid ActorUserId {get;private set;}
    public bool Approved {get;private set;}
    public string Reason {get;private set;}="";
    public DateTimeOffset DecidedAtUtc {get;private set;}
    private ApprovalDecision(){}
    public ApprovalDecision(EquipmentRequest request,Guid reviewer,Guid actor,bool approved,string reason,DateTimeOffset now)
    {
        if(reviewer==request.RequesterEmployeeId)throw new RuleException("SelfApprovalForbidden");
        if(reviewer==Guid.Empty||actor==Guid.Empty)throw new RuleException("Forbidden");
        Reason=EquipmentRequest.Text(reason,!approved);
        RequestId=request.Id;RequesterEmployeeId=request.RequesterEmployeeId;ReviewerEmployeeId=reviewer;ActorUserId=actor;Approved=approved;DecidedAtUtc=now;
    }
}
