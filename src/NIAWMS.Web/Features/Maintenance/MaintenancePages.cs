using NIAWMS.Application.Common.Pagination;
using NIAWMS.Web.Features.Assets;
using NIAWMS.Web.Features.Custody;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Web.Controllers;
namespace NIAWMS.Web.Features.Maintenance;
public sealed record FaultsPage(Page<FaultRow> Data,FaultSearch Search);
public sealed record MaintenanceAssetPage(MaintenanceAsset Data,Page<FaultRow> Tickets,MaintenanceInput? Failed=null,string? Action=null);
public sealed record FaultPage(FaultDetails Data,MaintenanceInput? Failed=null,string? Action=null);
public sealed record MaintenanceEditor(Guid Id,string Action,MaintenanceInput Input,string Prefix,bool Inspection=false,bool Condition=false,bool Invalid=false);
public sealed record MaintenanceRetry(Guid Id,string Action,MaintenanceInput Input);
public static class MaintenancePresentation
{
    public static StatusText Fault(TicketState state)=>state switch
    {
        TicketState.Open=>new("Open", "warning"), TicketState.InProgress=>new("In progress", "warning"),
        TicketState.Closed=>new("Closed", "success"), _=>new("Unknown state", "neutral")
    };
    public static string Receipt(string action)=>action switch
    {
        "Report"=>"Fault report confirmed. Review current service and custody below.",
        "Note"=>"Service work recorded. Review the latest inspection state below.",
        "Inspect"=>"Inspection recorded. Review the latest ticket outcome below.",
        "Close"=>"Fault closure recorded. Service clearance is a separate decision.",
        "Clear"=>"Service clearance recorded. Review the current asset status below.",
        "Unavailable"=>"Unavailable hold recorded.", "Lost"=>"Lost status recorded.", "Retire"=>"Retirement recorded.", _=>"Service action recorded."
    };
    public static string Next(MaintenanceTicket ticket)=>ticket.State==TicketState.Closed?"Fault closed; review asset service separately.":ticket.LastInspection==InspectionOutcome.Passed?"Passed inspection recorded; manager closure is next.":ticket.LastInspection==InspectionOutcome.Failed?"Inspection failed; resolve the issue and inspect again.":"A fresh ticket inspection is required before closure.";
    public static string Action(ServiceActionKind kind)=>kind switch{ServiceActionKind.ReturnInspection=>"Return inspected",ServiceActionKind.FaultReported=>"Fault reported",ServiceActionKind.Note=>"Service note",ServiceActionKind.Inspection=>"Inspection recorded",ServiceActionKind.FaultClosed=>"Fault closed",ServiceActionKind.Cleared=>"Cleared for service",ServiceActionKind.Unavailable=>"Marked unavailable",ServiceActionKind.Lost=>"Marked lost",ServiceActionKind.Retired=>"Retired",_=>"Service action"};
    public static string Error(string code)=>code switch
    {
        "InvalidField"=>"Enter a description or required service/inspection notes using 1–500 characters.",
        "FaultAlreadyClosed"=>"This fault is closed. Its history cannot be edited or reopened. Report a new fault if needed.",
        "PassedInspectionRequired"=>"Record a passed inspection after the latest service work before closing this fault.",
        "InspectionRequired"=>"Record a valid inspection outcome, notes and a good/fair repaired condition when clearing service.",
        "AssetNotReadyForService"=>"Clearance requires no open custody, no unresolved faults, a passed inspection and a good/fair observed condition.",
        "ExceptionalStateRequiresRecovery"=>"Lost or Retired equipment cannot be reactivated through ordinary hold, return or clearance operations.",
        "InvalidServiceState"=>"This service transition is no longer available. Reload the current asset state.",
        _=>CustodyPresentation.Error(code)
    };
}
