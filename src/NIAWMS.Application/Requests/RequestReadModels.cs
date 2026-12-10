using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
namespace NIAWMS.Application.Requests;
public sealed record RequestSearch(int Page=1,bool Mine=true,bool Queue=false);
public sealed record RequestRow(Guid Id,string Asset,string Requester,string Department,RequestState State,DateTimeOffset DueUtc,DateTimeOffset CreatedUtc);
public sealed record RequestAsset(Guid Id,string Tag,string Item,string Make,string Model);
public sealed record RequestDetails(EquipmentRequest Request,string Asset,string Requester,string Department,ApprovalDecision? Decision,string? Reviewer,bool CanEdit,bool CanSubmit,bool CanCancel,bool CanDecide)
{public Guid? CustodyId {get;init;}}
