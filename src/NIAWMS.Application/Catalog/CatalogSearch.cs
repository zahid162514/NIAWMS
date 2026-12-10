using NIAWMS.Application.Common.Pagination;
using NIAWMS.Domain.Catalog;

namespace NIAWMS.Application.Catalog;

public enum MasterKind { Category=1, Warehouse=2, Location=3 }
public sealed record AssetSearch(string? Term=null,bool IncludeArchived=false,int Page=1,Guid? ItemId=null);
public sealed record ItemSearch(string? Term=null,bool IncludeInactive=false,int Page=1,TrackingType? TrackingType=null);
