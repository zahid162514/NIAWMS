using NIAWMS.Domain.Organization;

namespace NIAWMS.Domain.Catalog;

public enum TrackingType { Serialized = 1, Quantity = 2 }
public enum AssetCondition { Good = 1, Fair = 2, Damaged = 3, MissingComponents = 4 }
public enum ServiceStatus { InService = 1, Unavailable = 2, UnderMaintenance = 3, Lost = 4, Retired = 5 }

public static class CatalogRules
{
    public static readonly string[] Units = ["EA", "M", "KG", "L"];
    public static string Text(string? value, int max, bool required = true)
    {
        var text = value?.Trim() ?? "";
        if (text.Length > max || (required && text.Length == 0)) throw new RuleException("InvalidField");
        return text;
    }
    public static string Unit(string value, TrackingType type)
    {
        var code = value.Trim().ToUpperInvariant();
        if (!Enum.IsDefined(type) || !Units.Contains(code) || (type == TrackingType.Serialized && code != "EA"))
            throw new RuleException("InvalidTrackingUnit");
        return code;
    }
    public static void RequireVersion(byte[] current, byte[] expected)
    {
        if (expected.Length != 8 || !current.SequenceEqual(expected)) throw new RuleException("Conflict");
    }
}

public abstract class CatalogMaster
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";
    public bool IsActive { get; private set; } = true;
    public byte[] RowVersion { get; set; } = [];
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    protected CatalogMaster() { }
    protected CatalogMaster(string code, string name, DateTimeOffset now)
    { Code = OrganizationRules.NormalizeCode(code); Name = CatalogRules.Text(name,160); UpdatedAtUtc = now; }
    public void Update(string code, string name, bool active, byte[] version, DateTimeOffset now)
    {
        CatalogRules.RequireVersion(RowVersion,version);
        if (Code != OrganizationRules.NormalizeCode(code)) throw new RuleException("CodeIsImmutable");
        Name = CatalogRules.Text(name,160); IsActive = active; UpdatedAtUtc = now;
    }
}
public sealed class Category : CatalogMaster
{
    private Category() { }
    public Category(string code,string name,DateTimeOffset now) : base(code,name,now) { }
}
public sealed class Warehouse : CatalogMaster
{
    private Warehouse() { }
    public Warehouse(string code,string name,DateTimeOffset now) : base(code,name,now) { }
}
public sealed class StorageLocation : CatalogMaster
{
    public Guid WarehouseId { get; private set; }
    private StorageLocation() { }
    public StorageLocation(Guid warehouseId,string code,string name,DateTimeOffset now) : base(code,name,now) => WarehouseId=warehouseId;
}
public sealed class CatalogItem : CatalogMaster
{
    public Guid CategoryId { get; private set; }
    public TrackingType TrackingType { get; private set; }
    public string UnitCode { get; private set; } = "EA";
    private CatalogItem() { }
    public CatalogItem(string code,string name,Guid categoryId,TrackingType trackingType,string unit,DateTimeOffset now) : base(code,name,now)
    { CategoryId=categoryId; TrackingType=trackingType; UnitCode=CatalogRules.Unit(unit,trackingType); }
    public void Edit(string code,string name,Guid categoryId,TrackingType trackingType,string unit,bool active,bool hasReferences,byte[] version,DateTimeOffset now)
    {
        var normalizedUnit=CatalogRules.Unit(unit,trackingType);
        if (hasReferences && (trackingType != TrackingType || normalizedUnit != UnitCode)) throw new RuleException("TrackingModelIsLocked");
        Update(code,name,active,version,now);
        CategoryId=categoryId; TrackingType=trackingType; UnitCode=normalizedUnit;
    }
}
public sealed class Asset
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string AssetTag { get; private set; } = "";
    public Guid CatalogItemId { get; private set; }
    public string SerialNumber { get; private set; } = "";
    public string Make { get; private set; } = "";
    public string Model { get; private set; } = "";
    public AssetCondition Condition { get; private set; }
    public ServiceStatus ServiceStatus { get; private set; }
    public Guid LastStorageLocationId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public byte[] RowVersion { get; set; } = [];
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    private Asset() { }
    public Asset(string tag,Guid itemId,TrackingType trackingType,string? serial,string make,string model,Guid locationId,AssetCondition condition,DateTimeOffset now)
    {
        if (trackingType != TrackingType.Serialized || !Enum.IsDefined(condition)) throw new RuleException("InvalidAssetRegistration");
        AssetTag=OrganizationRules.NormalizeCode(tag); CatalogItemId=itemId; LastStorageLocationId=locationId;
        SerialNumber=CatalogRules.Text(serial,160,false); Make=CatalogRules.Text(make,160); Model=CatalogRules.Text(model,160);
        Condition=condition; ServiceStatus=condition is AssetCondition.Good or AssetCondition.Fair ? ServiceStatus.InService : ServiceStatus.Unavailable;
        UpdatedAtUtc=now;
    }
    public void Edit(string? serial,string make,string model,byte[] version,DateTimeOffset now)
    {
        CatalogRules.RequireVersion(RowVersion,version);
        if (!IsActive) throw new RuleException("AssetArchived");
        SerialNumber=CatalogRules.Text(serial,160,false); Make=CatalogRules.Text(make,160); Model=CatalogRules.Text(model,160); UpdatedAtUtc=now;
    }
    public void Deactivate(byte[] version,DateTimeOffset now)
    {
        CatalogRules.RequireVersion(RowVersion,version);
        if (!IsActive || ServiceStatus != ServiceStatus.InService) throw new RuleException("AssetCannotBeArchived");
        IsActive=false; UpdatedAtUtc=now;
    }
    public void RequireCheckout(AssetCondition observed)
    {
        if(!IsActive||ServiceStatus!=ServiceStatus.InService||Condition is not (AssetCondition.Good or AssetCondition.Fair))throw new RuleException("AssetNotEligible");
        if(observed is not (AssetCondition.Good or AssetCondition.Fair))throw new RuleException("IssueConditionUnsafe");
    }
    public void RecordHandover(AssetCondition observed,DateTimeOffset now)
    {RequireCheckout(observed);Condition=observed;UpdatedAtUtc=now;}
    public void HoldForFault(DateTimeOffset now)
    {
        if(ServiceStatus is not (ServiceStatus.Lost or ServiceStatus.Retired))ServiceStatus=ServiceStatus.UnderMaintenance;
        UpdatedAtUtc=now;
    }
    public void ClearForService(bool hasCustody,bool hasFaults,bool passed,AssetCondition observed,DateTimeOffset now)
    {
        if(!IsActive)throw new RuleException("AssetArchived");
        if(ServiceStatus is ServiceStatus.Lost or ServiceStatus.Retired)throw new RuleException("ExceptionalStateRequiresRecovery");
        if(hasCustody||hasFaults||!passed||observed is not (AssetCondition.Good or AssetCondition.Fair))throw new RuleException("AssetNotReadyForService");
        if(ServiceStatus==ServiceStatus.InService)throw new RuleException("InvalidServiceState");
        Condition=observed;ServiceStatus=ServiceStatus.InService;UpdatedAtUtc=now;
    }
    private void RequireOrdinaryServiceChange()
    {
        if(!IsActive)throw new RuleException("AssetArchived");
        if(ServiceStatus is ServiceStatus.Lost or ServiceStatus.Retired)throw new RuleException("ExceptionalStateRequiresRecovery");
    }
    public void SetUnavailable(DateTimeOffset now)
    {RequireOrdinaryServiceChange();if(ServiceStatus!=ServiceStatus.InService)throw new RuleException("InvalidServiceState");ServiceStatus=ServiceStatus.Unavailable;UpdatedAtUtc=now;}
    public void MarkLost(DateTimeOffset now){RequireOrdinaryServiceChange();ServiceStatus=ServiceStatus.Lost;UpdatedAtUtc=now;}
    public void Retire(DateTimeOffset now){RequireOrdinaryServiceChange();ServiceStatus=ServiceStatus.Retired;UpdatedAtUtc=now;}
    public void RecordPhysicalReturn(AssetCondition condition,Guid location,bool failedInspection,bool hasOpenFaults,DateTimeOffset now)
    {
        if(!Enum.IsDefined(condition)||location==Guid.Empty)throw new RuleException("InvalidReturn");
        Condition=condition;LastStorageLocationId=location;UpdatedAtUtc=now;
        if(failedInspection||hasOpenFaults||condition is AssetCondition.Damaged or AssetCondition.MissingComponents)HoldForFault(now);
        // Physical receipt never clears existing Unavailable/UnderMaintenance/Lost/Retired holds.
    }
}
