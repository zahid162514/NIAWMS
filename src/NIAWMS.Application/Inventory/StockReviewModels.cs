using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Inventory;

namespace NIAWMS.Application.Inventory;
public sealed record ReviewSearch(int Page=1,bool PendingOnly=false,bool Mine=false);
public sealed record CountRow(Guid Id,string Item,string Location,decimal Expected,decimal? Observed,string Unit,ReviewState State,Guid Author,DateTimeOffset AtUtc);
public sealed record AdjustmentRow(Guid Id,string Item,string Location,decimal Delta,string Unit,ReviewState State,Guid Author,DateTimeOffset AtUtc);
public sealed record CountDetails(InventoryCount Count,string Item,string Location,decimal CurrentBalance,Guid? MovementId,bool CanSubmit,bool CanCancel,bool CanReview)
{public bool IsStale {get;init;} public bool CanPost {get;init;}}
public sealed record AdjustmentDetails(AdjustmentProposal Proposal,string Item,string Location,decimal CurrentBalance,Guid? MovementId,bool CanReview);
