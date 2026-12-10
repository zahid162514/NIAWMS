using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Inventory;
using NIAWMS.Web.Controllers;
using NIAWMS.Domain.Inventory;
namespace NIAWMS.Web.Features.Inventory;
public sealed record StockOperationPage(string Kind,StockOperationInput Input,StockLookups Lookups,StockTarget? Target,string? RelatedReference);
public sealed record CountsPage(Page<CountRow> Data,ReviewSearch Search,bool CanPost);
public sealed record AdjustmentsPage(Page<AdjustmentRow> Data,ReviewSearch Search,bool CanPost);
public sealed record CountPage(CountDetails Data,ReviewActionInput? Draft=null,string? Action=null);
public sealed record AdjustmentPage(AdjustmentDetails Data,ReviewActionInput? Draft=null);
public sealed record ReviewEditor(string Action,ReviewActionInput Input,string Prefix,string Unit,bool Observed=false,bool Decision=false,bool BlockApproval=false,bool Invalid=false,decimal? Expected=null);
public static class StockReviewPresentation
{
    public static string Tone(ReviewState state)=>state switch
    {ReviewState.Posted=>"status--success",ReviewState.Submitted=>"status--warning",ReviewState.Rejected=>"status--danger",_=>""};
    public static string StateLabel(ReviewState state)=>state switch
    {ReviewState.Submitted=>"Awaiting review",ReviewState.Posted=>"Posted",_=>state.ToString()};
    public static string Error(string code)=>code switch
    {
        "InvalidQuantity"=>"Use at most three decimal places within the supported range. Counts allow zero; transfers need a positive amount; adjustment deltas must be nonzero.",
        "InsufficientStock"=>"Current stock is insufficient for this change. Neither the stock change nor an approval was posted.",
        "IndependentReviewRequired"=>"A different warehouse manager must review this record. You cannot review your own work, even if you hold multiple roles.",
        "StaleSnapshot"=>"Stock changed after this count was opened. The counter must cancel it and open a new count; the snapshot cannot be overwritten.",
        "InvalidReviewState"=>"This record has already moved to another state. Reload it before taking another action.",
        "InvalidTransfer"=>"Choose different source and destination bins in the same warehouse.",
        "InvalidRelatedMovement"=>"The related movement does not match this operation's item and locations. A compensating transfer must reverse its original bins.",
        "InvalidAdjustment"=>"This adjustment must link to exactly one submitted count or adjustment proposal.",
        _=>StockPresentation.Error(code)
    };
}


public sealed record ReviewQuantitySummary(string Unit,decimal Expected,decimal? Observed,decimal? Delta,bool IsCount,bool Stale=false,bool Posted=false,bool Pending=false);
public sealed record ReviewStep(int Number,string Label,string Tone,bool Current,DateTimeOffset? At);
public sealed record ReviewLifecycle(IReadOnlyList<ReviewStep> Steps)
{
    public static ReviewLifecycle ForCount(InventoryCount c)=>Build(c.State,c.OpenedAtUtc,c.SubmittedAtUtc,c.DecidedAtUtc,true);
    public static ReviewLifecycle ForAdjustment(AdjustmentProposal p)=>Build(p.State,null,p.SubmittedAtUtc,p.DecidedAtUtc,false);
    private static ReviewLifecycle Build(ReviewState state,DateTimeOffset? opened,DateTimeOffset? submitted,DateTimeOffset? decided,bool count)
    {
        var steps=new List<ReviewStep>();
        void Add(string label,DateTimeOffset? at,bool current)=>steps.Add(new(steps.Count+1,label,current?"current":at.HasValue?"complete":"future",current,at));
        if(count)Add("Snapshot opened",opened,state==ReviewState.Draft);
        if(state!=ReviewState.Cancelled||submitted.HasValue)Add(count?"Observation submitted":"Proposal submitted",submitted,state==ReviewState.Submitted);
        Add(state switch {ReviewState.Posted=>"Approved / posted",ReviewState.Rejected=>"Rejected",ReviewState.Cancelled=>"Cancelled",_=>"Independent decision"},decided,state is ReviewState.Posted or ReviewState.Rejected or ReviewState.Cancelled);
        return new(steps);
    }
}
public sealed record ReviewLivePreview(string Unit,decimal Balance,bool Count);

public sealed record ReviewQueueSummary(int Total, ReviewSearch Search, string RecordLabel);
public sealed record RejectedReviewAction(ReviewActionInput Input, bool ShowDecision, string ReloadGuidance);
