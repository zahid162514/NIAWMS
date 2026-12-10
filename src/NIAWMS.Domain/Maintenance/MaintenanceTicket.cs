using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Maintenance;
public enum TicketState { Open=1, InProgress=2, Closed=3 }
public enum ServiceActionKind { ReturnInspection=1, FaultReported=2, Note=3, Inspection=4, FaultClosed=5, Cleared=6, Unavailable=7, Lost=8, Retired=9 }
public sealed class MaintenanceTicket
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid AssetId {get;private set;}
    public Guid ReporterUserId {get;private set;}
    public string Description {get;private set;}="";
    public TicketState State {get;private set;}=TicketState.Open;
    public Guid? SourceReturnId {get;private set;}
    public Guid? ReportedCustodyId {get;private set;}
    public InspectionOutcome? LastInspection {get;private set;}
    public DateTimeOffset? LastInspectedAtUtc {get;private set;}
    public Guid? ClosedByUserId {get;private set;}
    public DateTimeOffset? ClosedAtUtc {get;private set;}
    public DateTimeOffset? UpdatedAtUtc {get;private set;}
    public DateTimeOffset ReportedAtUtc {get;private set;}
    public byte[] RowVersion {get;set;}=[];
    private MaintenanceTicket(){}
    public MaintenanceTicket(Guid asset,Guid reporter,string description,Guid? sourceReturn,DateTimeOffset now,Guid? custodyId=null)
    {
        if(asset==Guid.Empty||reporter==Guid.Empty||sourceReturn==Guid.Empty)throw new RuleException("InvalidFault");
        if(custodyId==Guid.Empty||(custodyId is not null&&sourceReturn is not null))throw new RuleException("InvalidFault");
        AssetId=asset;ReporterUserId=reporter;Description=CatalogRules.Text(description,500);SourceReturnId=sourceReturn;ReportedAtUtc=now;ReportedCustodyId=custodyId;UpdatedAtUtc=now;
    }
    private void Open(){if(State==TicketState.Closed)throw new RuleException("FaultAlreadyClosed");}
    public void Note(DateTimeOffset now)
    {Open();State=TicketState.InProgress;LastInspection=null;LastInspectedAtUtc=null;UpdatedAtUtc=now;}
    public void Inspect(InspectionOutcome outcome,DateTimeOffset now)
    {Open();if(!Enum.IsDefined(outcome))throw new RuleException("InspectionRequired");State=TicketState.InProgress;LastInspection=outcome;LastInspectedAtUtc=now;UpdatedAtUtc=now;}
    public void Close(Guid actor,DateTimeOffset now)
    {
        Open();if(LastInspection!=InspectionOutcome.Passed)throw new RuleException("PassedInspectionRequired");
        if(actor==Guid.Empty)throw new RuleException("Forbidden");State=TicketState.Closed;ClosedByUserId=actor;ClosedAtUtc=now;UpdatedAtUtc=now;
    }
}
public sealed class ServiceAction
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid? TicketId {get;private set;}
    public Guid? AssetId {get;private set;}
    public Guid ActorUserId {get;private set;}
    public DateTimeOffset AtUtc {get;private set;}
    public ServiceActionKind Kind {get;private set;}=ServiceActionKind.ReturnInspection;
    public InspectionOutcome? Inspection {get;private set;}
    public AssetCondition? ObservedCondition {get;private set;}
    public string Notes {get;private set;}="";
    private ServiceAction(){}
    public ServiceAction(Guid ticket,Guid actor,InspectionOutcome inspection,string notes,DateTimeOffset now)
    {
        if(ticket==Guid.Empty||actor==Guid.Empty||!Enum.IsDefined(inspection))throw new RuleException("InvalidFault");
        TicketId=ticket;ActorUserId=actor;Inspection=inspection;Notes=CatalogRules.Text(notes,500);AtUtc=now;
    }
    public static ServiceAction ForTicket(Guid ticket,Guid actor,ServiceActionKind kind,InspectionOutcome? outcome,string notes,DateTimeOffset now)
    {
        if(kind is not (ServiceActionKind.FaultReported or ServiceActionKind.Note or ServiceActionKind.Inspection or ServiceActionKind.FaultClosed))throw new RuleException("InvalidServiceAction");
        if((kind is ServiceActionKind.Inspection or ServiceActionKind.FaultClosed)?outcome is null||!Enum.IsDefined(outcome.Value):outcome is not null)throw new RuleException("InspectionRequired");
        if(kind==ServiceActionKind.FaultClosed&&outcome!=InspectionOutcome.Passed)throw new RuleException("PassedInspectionRequired");
        if(ticket==Guid.Empty||actor==Guid.Empty)throw new RuleException("InvalidServiceAction");
        return new(){TicketId=ticket,ActorUserId=actor,Kind=kind,Inspection=outcome,Notes=CatalogRules.Text(notes,500),AtUtc=now};
    }
    public static ServiceAction ForAsset(Guid asset,Guid actor,ServiceActionKind kind,string notes,DateTimeOffset now,AssetCondition? condition=null)
    {
        if(asset==Guid.Empty||actor==Guid.Empty||kind is not (ServiceActionKind.Cleared or ServiceActionKind.Unavailable or ServiceActionKind.Lost or ServiceActionKind.Retired))throw new RuleException("InvalidServiceAction");
        if(kind==ServiceActionKind.Cleared&&condition is not (AssetCondition.Good or AssetCondition.Fair))throw new RuleException("InspectionRequired");
        return new(){AssetId=asset,ActorUserId=actor,Kind=kind,Inspection=kind==ServiceActionKind.Cleared?InspectionOutcome.Passed:null,ObservedCondition=kind==ServiceActionKind.Cleared?condition:null,Notes=CatalogRules.Text(notes,500),AtUtc=now};
    }
}
