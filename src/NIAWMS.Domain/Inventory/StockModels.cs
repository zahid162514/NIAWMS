using NIAWMS.Domain.Organization;

namespace NIAWMS.Domain.Inventory;

public static class StockQuantity
{
    public const decimal Maximum=999999999999999.999m;
    public static void Require(decimal quantity,string unit,bool signed=false)
    {
        if(quantity==0 || (!signed && quantity<0) || quantity>Maximum || quantity< -Maximum
            || decimal.Round(quantity,3)!=quantity) throw new RuleException("InvalidQuantity");
        if(unit is not ("EA" or "M" or "KG" or "L")) throw new RuleException("InvalidUnit");
        if(unit=="EA" && decimal.Truncate(quantity)!=quantity) throw new RuleException("WholeUnitsRequired");
    }
}
public sealed class StockBalance
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid CatalogItemId {get;private set;}
    public Guid StorageLocationId {get;private set;}
    public decimal Quantity {get;private set;}
    public DateTimeOffset UpdatedAtUtc {get;private set;}
    public byte[] RowVersion {get;set;}=[];
    private StockBalance(){}
    public StockBalance(Guid itemId,Guid locationId)
    {
        if(itemId==Guid.Empty || locationId==Guid.Empty)throw new RuleException("InvalidStockTarget");
        CatalogItemId=itemId;StorageLocationId=locationId;
    }
    public void ApplyDelta(decimal delta,string unit,DateTimeOffset now)
    {
        StockQuantity.Require(delta,unit,true);
        decimal next;
        try { next=checked(Quantity+delta); } catch(OverflowException){throw new RuleException("QuantityOutOfRange");}
        if(next<0)throw new RuleException("InsufficientStock");
        if(next>StockQuantity.Maximum)throw new RuleException("QuantityOutOfRange");
        Quantity=next;UpdatedAtUtc=now;
    }
    public void Touch(DateTimeOffset now)=>UpdatedAtUtc=now;
}
public enum StockMovementType { Receipt=1,Issue=2,Transfer=3,Adjustment=4 }
public sealed partial class StockMovement
{
    private readonly List<StockMovementLine> _lines=[];
    public IReadOnlyCollection<StockMovementLine> Lines=>_lines.AsReadOnly();
    public Guid Id {get;private set;}=Guid.NewGuid();
    public string Reference {get;private set;}="";
    public StockMovementType Type {get;private set;}
    public Guid OperationReceiptId {get;private set;}
    public Guid ActorId {get;private set;}
    public DateTimeOffset PostedAtUtc {get;private set;}
    public DateOnly BusinessDate {get;private set;}
    public string BusinessReference {get;private set;}="";
    public string Reason {get;private set;}="";
    public Guid? RecipientEmployeeId {get;private set;}
    public Guid? RecipientDepartmentId {get;private set;}
    public Guid? RelatedMovementId {get;private set;}
    public Guid? CountId {get;private set;}
    public Guid? AdjustmentId {get;private set;}
    private StockMovement(){}
    public StockMovement(StockMovementType type,Guid receiptId,Guid actorId,DateTimeOffset now,DateOnly businessDate,
        string businessReference,string reason,Guid? employeeId,Guid? departmentId,Guid itemId,Guid locationId,
        decimal signedQuantity,string unit,decimal balanceAfter)
    {
        if(type is not (StockMovementType.Receipt or StockMovementType.Issue))throw new RuleException("InvalidMovementType");
        if(receiptId==Guid.Empty || actorId==Guid.Empty || itemId==Guid.Empty || locationId==Guid.Empty)throw new RuleException("InvalidStockTarget");
        StockQuantity.Require(signedQuantity,unit,true);
        if(balanceAfter<0 || balanceAfter>StockQuantity.Maximum)throw new RuleException("QuantityOutOfRange");
        if(type==StockMovementType.Receipt && (signedQuantity<0 || employeeId is not null || departmentId is not null))throw new RuleException("InvalidReceipt");
        if(type==StockMovementType.Issue && (signedQuantity>0 || (employeeId is null)==(departmentId is null)))throw new RuleException("RecipientRequired");
        BusinessReference=Text(businessReference,100,type==StockMovementType.Receipt);
        Reason=Text(reason,500,type==StockMovementType.Issue);
        if(businessDate==default)throw new RuleException("InvalidBusinessDate");
        Type=type;OperationReceiptId=receiptId;ActorId=actorId;PostedAtUtc=now;BusinessDate=businessDate;
        RecipientEmployeeId=employeeId;RecipientDepartmentId=departmentId;Reference="STK-"+Id.ToString("N");
        _lines.Add(new(Id,itemId,locationId,signedQuantity,unit,balanceAfter));
    }
    public static string Text(string? value,int maximum,bool required=true)
    {
        var text=value?.Trim()??"";
        if(text.Length>maximum || (required&&text.Length==0))throw new RuleException("InvalidStockText");
        return text;
    }
}
public sealed class StockMovementLine
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid MovementId {get;private set;}
    public Guid CatalogItemId {get;private set;}
    public Guid StorageLocationId {get;private set;}
    public decimal SignedQuantity {get;private set;}
    public string UnitCode {get;private set;}="";
    public decimal BalanceAfter {get;private set;}
    private StockMovementLine(){}
    internal StockMovementLine(Guid movementId,Guid itemId,Guid locationId,decimal quantity,string unit,decimal balanceAfter)
    {MovementId=movementId;CatalogItemId=itemId;StorageLocationId=locationId;SignedQuantity=quantity;UnitCode=unit;BalanceAfter=balanceAfter;}
}
public sealed class OperationReceipt
{
    public Guid Id {get;private set;}=Guid.NewGuid();
    public Guid ActorId {get;private set;}
    public string OperationName {get;private set;}="";
    public Guid Key {get;private set;}
    public string PayloadHash {get;private set;}="";
    public Guid? ResultId {get;private set;}
    public decimal? ResultBalance {get;private set;}
    public DateTimeOffset? CompletedAtUtc {get;private set;}
    public string ResultKind {get;private set;}="Movement";
    private OperationReceipt(){}
    public OperationReceipt(Guid actorId,string operationName,Guid key,string payloadHash)
    {
        if(actorId==Guid.Empty || key==Guid.Empty || string.IsNullOrWhiteSpace(operationName) || operationName.Length>80
            || payloadHash.Length!=64 || payloadHash.Any(c=>!char.IsAsciiHexDigit(c)))throw new RuleException("InvalidOperationKey");
        ActorId=actorId;OperationName=operationName;Key=key;PayloadHash=payloadHash;
    }
    public void Complete(Guid resultId,decimal? resultBalance,DateTimeOffset now,string resultKind="Movement")
    {
        if(CompletedAtUtc is not null)throw new RuleException("OperationAlreadyCompleted");
        if(resultId==Guid.Empty || resultBalance<0 || resultBalance>StockQuantity.Maximum)throw new RuleException("InvalidOperationResult");
        if(resultKind is not ("Movement" or "Count" or "Adjustment" or "Request" or "Custody" or "MaintenanceTicket" or "MaintenanceAsset" or "Asset") || (resultKind is "Request" or "Custody" or "MaintenanceTicket" or "MaintenanceAsset" or "Asset" ? resultBalance is not null : resultBalance is null))throw new RuleException("InvalidOperationResult");
        ResultId=resultId;ResultBalance=resultBalance;CompletedAtUtc=now;ResultKind=resultKind;
    }
}

