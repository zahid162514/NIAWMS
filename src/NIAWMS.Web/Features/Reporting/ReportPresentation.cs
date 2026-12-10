using NIAWMS.Web.Features.Administration;
using NIAWMS.Application.Reporting;
namespace NIAWMS.Web.Features.Reporting;
public sealed record ReportFilterProblem(ReportSearch Search,string Code);
public sealed record ReportColumns(string Record,string Detail,string State,string Time,string Description,string SearchHint);
public sealed record AuditEventDetails(string Code,Guid? RecordId,Guid? ActorId,string? Reason);
public static class ReportPresentation
{
    public static string Title(ReportKind kind)=>kind switch
    {
        ReportKind.Assets=>"Asset register",ReportKind.Assignments=>"Assignments",ReportKind.Requests=>"Equipment requests",
        ReportKind.Balances=>"Stock balances",ReportKind.Movements=>"Movement history",ReportKind.AssetHistory=>"Asset history",_=>"Audit history"
    };
    public static ReportColumns Columns(ReportKind kind)=>kind switch
    {
        ReportKind.Assets=>new("Asset tag","Catalog item","Service status","Updated (Dhaka)","Active serialized equipment and recorded service status.","Asset tag or catalog item"),
        ReportKind.Assignments=>new("Asset tag","Employee / department at issue","Custody status","Due (Dhaka)","Physical custody records; department is recorded at issue.","Asset tag, employee or department"),
        ReportKind.Requests=>new("Asset tag","Requester","Request status","Created (Dhaka)","Equipment requests within your authorized scope.","Asset tag or requester"),
        ReportKind.Balances=>new("Item code / name","Warehouse / location","Stock state","Updated (Dhaka)","Recorded stock by item and storage location.","Item code, name or location code"),
        ReportKind.Movements=>new("Item / location code","Movement reference","Movement type","Posted (Dhaka)","Immutable movement lines; a transfer may appear in two rows.","Item code, location code or reference"),
        ReportKind.AssetHistory=>new("Event","Record","Outcome","Recorded (Dhaka)","Recorded audit events for the selected asset.","Event code, record ID, actor ID or reason"),
        _=>new("Event","Record","Outcome","Recorded (Dhaka)","Audit events within your authorized scope.","Event code, record ID, actor ID or reason")
    };
    public static string SortLabel(ReportKind kind,string sort)=>sort switch
    {
        "name"=>kind is ReportKind.Audit or ReportKind.AssetHistory?"Event code (A–Z)":kind is ReportKind.Balances or ReportKind.Movements?"Item code (A–Z)":"Asset tag (A–Z)",
        "newest"=>kind==ReportKind.Assignments?"Latest due first":"Most recent first",
        _=>kind==ReportKind.Assignments?"Earliest due first":"Oldest first"
    };
    public static string? Controller(ReportKind kind)=>kind switch
    {ReportKind.Assets=>"Assets",ReportKind.Assignments=>"Custody",ReportKind.Requests=>"Requests",ReportKind.Movements=>"Stock",_=>null};
    public static string Action(ReportKind kind)=>kind switch{ReportKind.Assets=>"Detail",ReportKind.Movements=>"Movement",_=>"Details"};
    public static string Unit(string unit,int count)=>count==1?unit switch{"assets"=>"asset","assignments"=>"assignment","requests"=>"request",_=>unit}:unit;
    public static string ShortId(Guid? id)=>id is {} value?value.ToString("N")[..8]+"…"+value.ToString("N")[^4..]:"—";
    public static string Label(string value)=>value switch
    {
        "UnderMaintenance"=>"Under maintenance","InService"=>"In service","Pending"=>"Pending decisions",
        "Available"=>"Available equipment","Service"=>"Service & exceptions","Approved"=>"Approved — awaiting issue",
        "EquipmentRequest"=>"Equipment request","CatalogItem"=>"Catalog item","MaintenanceTicket"=>"Maintenance ticket",
        "StockMovement"=>"Stock movement","InventoryCount"=>"Inventory count","AdjustmentProposal"=>"Adjustment proposal","ImportBatch"=>"Import batch",
        _=>value
    };
    public static string Tone(string value)=>value switch
    {
        "Available" or "InService" or "Active" or "Closed" or "Returned" or "Success"=>"status--success",
        "Submitted" or "Pending" or "Approved" or "Open" or "UnderMaintenance"=>"status--warning",
        "Overdue" or "Rejected" or "Disabled" or "Faulty" or "Retired"=>"status--danger",_=>""
    };
    private static string SecurityEvent(string code)
    {
        var label=IdentityPresentation.Event(code);
        return label=="Security event"?"Activity recorded":label;
    }
    public static string Event(string code)=>code switch
    {
        "MasterSaved"=>"Category or location saved","CatalogItemSaved"=>"Catalog item saved","AssetRegistered"=>"Asset registered",
        "AssetDetailsEdited"=>"Asset details edited","AssetArchived"=>"Asset archived","AssetCheckedOut"=>"Asset checked out","AssetReturned"=>"Asset returned",
        "RequestDraftSaved"=>"Request draft saved","RequestSubmitted"=>"Request submitted","RequestApproved"=>"Request approved",
        "RequestRejected"=>"Request rejected","RequestCancelled"=>"Request cancelled","RequestIssued"=>"Request issued",
        "RequestReturned"=>"Request returned","RequestClosed"=>"Request closed","FaultReported"=>"Fault reported",
        "AssetHeldForFault"=>"Asset held for fault","ReturnFaultReported"=>"Fault reported on return",
        "StockReceived"=>"Stock received","StockIssued"=>"Stock issued","StockTransferred"=>"Stock transferred",
        "CountOpened"=>"Count opened","CountSubmitted"=>"Count submitted","CountCancelled"=>"Count cancelled",
        "CountRejected"=>"Count rejected","CountPosted"=>"Count posted","AdjustmentSubmitted"=>"Adjustment submitted",
        "AdjustmentRejected"=>"Adjustment rejected","AdjustmentPosted"=>"Adjustment posted",
        "ImportStarted"=>"Import started","ImportRowApplied"=>"Import row applied","ImportCompleted"=>"Import completed",
        _=>SecurityEvent(code)
    };
}
