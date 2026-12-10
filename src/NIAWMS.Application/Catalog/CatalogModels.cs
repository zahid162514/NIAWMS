using NIAWMS.Domain.Catalog;

namespace NIAWMS.Application.Catalog;

public sealed record NamedOption(Guid Id,string Code,string Name,bool IsActive,string Version);
public sealed record LocationOption(Guid Id,Guid WarehouseId,string Code,string Name,bool IsActive,string Version);
public sealed record ItemRow(Guid Id,string Code,string Name,Guid CategoryId,string Category,TrackingType TrackingType,string UnitCode,bool IsActive,string Version)
{
    // Loaded for the detail/editor query only; null means the list projection did not load this fact.
    public bool? TrackingLocked { get; init; }
}
public sealed record AssetRow(Guid Id,string Tag,string Item,string Make,string Model,bool IsActive,ServiceStatus ServiceStatus);
public sealed record AssetHistory(DateTimeOffset AtUtc,string Action,string? Reason);
public sealed record AssetUse(bool HasOpenCustody,bool HasOpenFault,bool CatalogActive,Guid? CustodyId,string? Custodian,DateTimeOffset? DueUtc);
public sealed record AssetDetails(AssetRow Summary,Guid ItemId,string? SerialNumber,string? Condition,string? Location,string? Version,bool CanManage,IReadOnlyList<AssetHistory> History)
{public AssetUse? Use {get;init;}}
public sealed record CatalogLookups(IReadOnlyList<NamedOption> Categories,IReadOnlyList<NamedOption> Warehouses,IReadOnlyList<LocationOption> Locations,IReadOnlyList<ItemRow> Items,bool CanManage);
