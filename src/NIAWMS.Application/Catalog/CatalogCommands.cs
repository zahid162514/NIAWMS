using NIAWMS.Domain.Catalog;

namespace NIAWMS.Application.Catalog;

public sealed record SaveMasterCommand(MasterKind Kind,Guid? Id,string Code,string Name,bool IsActive,Guid? WarehouseId,byte[] Version);
public sealed record SaveItemCommand(Guid? Id,string Code,string Name,Guid CategoryId,TrackingType TrackingType,string UnitCode,bool IsActive,byte[] Version);
public sealed record RegisterAssetCommand(Guid ItemId,string Tag,string? SerialNumber,string Make,string Model,Guid LocationId,AssetCondition Condition);
public sealed record EditAssetCommand(Guid Id,string? SerialNumber,string Make,string Model,byte[] Version);

