using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.EquipmentOperations;
public enum InspectionOutcome { Passed=1, Failed=2 }
public sealed class ReturnRecord
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid CustodyId {get;private set;}
    public Guid AssetId {get;private set;}
    public Guid ReceivingLocationId {get;private set;}
    public Guid ReceivedByUserId {get;private set;}
    public DateTimeOffset ReceivedAtUtc {get;private set;}
    public AssetCondition ConditionIn {get;private set;}
    public string MissingComponents {get;private set;}="";
    public InspectionOutcome Inspection {get;private set;}
    public string InspectionNotes {get;private set;}="";
    public bool PhysicalReceived {get;private set;}
    public bool RequiresFault => Inspection==InspectionOutcome.Failed;
    private ReturnRecord(){}
    public ReturnRecord(AssetCustody custody,Guid location,Guid actor,AssetCondition condition,string missing,InspectionOutcome inspection,string notes,bool physicalReceived,DateTimeOffset now)
    {
        if(!physicalReceived)throw new RuleException("PhysicalReceiptRequired");
        if(custody.ClosedAtUtc is not null)throw new RuleException("CustodyAlreadyReturned");
        if(location==Guid.Empty||actor==Guid.Empty||!Enum.IsDefined(condition)||!Enum.IsDefined(inspection))throw new RuleException("InvalidReturn");
        MissingComponents=CatalogRules.Text(missing,500,false);InspectionNotes=CatalogRules.Text(notes,500);
        if(condition==AssetCondition.MissingComponents&&MissingComponents.Length==0)throw new RuleException("MissingComponentsRequired");
        if(inspection==InspectionOutcome.Passed&&(condition is AssetCondition.Damaged or AssetCondition.MissingComponents||MissingComponents.Length>0))throw new RuleException("InspectionMismatch");
        CustodyId=custody.Id;AssetId=custody.AssetId;ReceivingLocationId=location;ReceivedByUserId=actor;ConditionIn=condition;Inspection=inspection;PhysicalReceived=true;ReceivedAtUtc=now;
    }
}
