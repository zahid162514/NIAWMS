using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.EquipmentOperations;
public sealed class Checkout
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid RequestId {get;private set;}
    public Guid AssetId {get;private set;}
    public Guid EmployeeId {get;private set;}
    public Guid DepartmentIdAtIssue {get;private set;}
    public DateTimeOffset DueAtUtc {get;private set;}
    public Guid IssuedByUserId {get;private set;}
    public DateTimeOffset IssuedAtUtc {get;private set;}
    public AssetCondition ConditionOut {get;private set;}
    private Checkout(){}
    public Checkout(EquipmentRequest request,Guid actor,AssetCondition condition,DateTimeOffset now)
    {
        if(request.State!=RequestState.Approved||request.DepartmentIdAtSubmission is null)throw new RuleException("InvalidRequestState");
        if(actor==Guid.Empty)throw new RuleException("Forbidden");
        if(condition is not (AssetCondition.Good or AssetCondition.Fair))throw new RuleException("IssueConditionUnsafe");
        if(now<request.RequiredFromUtc)throw new RuleException("RequestNotStarted");
        if(now>=request.ExpectedReturnUtc)throw new RuleException("RequestExpired");
        RequestId=request.Id;AssetId=request.AssetId;EmployeeId=request.RequesterEmployeeId;DepartmentIdAtIssue=request.DepartmentIdAtSubmission.Value;
        DueAtUtc=request.ExpectedReturnUtc;IssuedByUserId=actor;IssuedAtUtc=now;ConditionOut=condition;
    }
}
