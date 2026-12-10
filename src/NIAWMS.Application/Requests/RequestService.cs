using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using System.Globalization;
using NIAWMS.Application.Catalog;
using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Requests;
public sealed class RequestService(IRequestStore store,ICurrentActor current,IIdempotentExecutor executor,IAuditWriter audit,IClock clock):IRequestService
{
    private async Task<(ActorContext Actor,RequestScope Scope)> Context(bool write=false,bool decide=false)
    {
        var actor=await current.RequireAsync();
        if(!actor.Permissions.Contains(RequestPermissions.Read)||(write&&!actor.Permissions.Contains(RequestPermissions.Create))
            ||(decide&&(!actor.Permissions.Contains(RequestPermissions.Decide)||!actor.MfaSatisfied))
            ||((write||decide)&&actor.Permissions.Contains(RequestPermissions.Mfa)&&!actor.MfaSatisfied))throw new RuleException("Forbidden");
        var person=await store.PersonAsync(actor.UserId)??throw new RuleException("ActiveEmployeeRequired");
        if(person.Id!=actor.EmployeeId)throw new RuleException("Forbidden");
        return (actor,new(person.Id,person.DepartmentId,actor.Permissions.Contains(RequestPermissions.All),actor.Permissions.Contains(RequestPermissions.Department)));
    }
    private static void Owner(EquipmentRequest r,RequestScope scope){if(r.RequesterEmployeeId!=scope.EmployeeId)throw new RuleException("NotFound");}
    private static void Reviewer(EquipmentRequest r,RequestScope scope)
    {
        if(r.DepartmentIdAtSubmission!=scope.DepartmentId)throw new RuleException("NotFound");
        if(r.RequesterEmployeeId==scope.EmployeeId)throw new RuleException("SelfApprovalForbidden");
    }
    private static string V(byte[] version)=>Convert.ToBase64String(version);
    private static string T(DateTimeOffset time)=>time.ToUniversalTime().ToString("O",CultureInfo.InvariantCulture);
    private static OperationRequest Operation(ActorContext actor,string name,Guid key,params string?[] fields)
    => StockPayload.CreateRequest(actor, "Requests." + name + ".v1", key, fields);
    public async Task<Page<RequestRow>> ListAsync(RequestSearch search)
    {
        var (_,scope)=await Context();
        if(search.Queue&&!scope.ReadDepartment)throw new RuleException("Forbidden");
        return await store.ListAsync(search with{Page=Math.Clamp(search.Page,1,10000)},scope);
    }
    public async Task<Page<RequestAsset>> AssetsAsync(string? term,int page=1)
    {await Context(true);return await store.AssetsAsync(term?.Trim()[..Math.Min(term.Trim().Length,100)],Math.Clamp(page,1,10000));}
    public async Task<RequestAsset> AssetAsync(Guid id)
    {await Context(true);return await store.AssetAsync(id)??throw new RuleException("InvalidRequestAsset");}
    public async Task<RequestDetails> DetailsAsync(Guid id)
    {
        var (actor,scope)=await Context();var d=await store.DetailsAsync(id,scope)??throw new RuleException("NotFound");var r=d.Request;
        var write=actor.Permissions.Contains(RequestPermissions.Create)&&(!actor.Permissions.Contains(RequestPermissions.Mfa)||actor.MfaSatisfied);
        var own=scope.EmployeeId==r.RequesterEmployeeId;
        return d with{CanEdit=write&&own&&r.State==RequestState.Draft,CanSubmit=write&&own&&r.State==RequestState.Draft,
            CanCancel=write&&own&&r.State is RequestState.Draft or RequestState.Submitted or RequestState.Approved,
            CanDecide=actor.Permissions.Contains(RequestPermissions.Decide)&&actor.MfaSatisfied&&!own&&scope.DepartmentId==r.DepartmentIdAtSubmission&&r.State==RequestState.Submitted};
    }
    public async Task<OperationResult> SaveAsync(SaveDraftCommand c)
    {
        var (actor,scope)=await Context(true);var purpose=EquipmentRequest.Text(c.Purpose);
        if(c.Id is {} existing)Owner(await store.FindAsync(existing,scope)??throw new RuleException("NotFound"),scope);
        return await executor.ExecuteResultAsync(Operation(actor,"Save",c.OperationKey,c.Id?.ToString("D"),c.AssetId.ToString("D"),purpose,T(c.FromUtc),T(c.DueUtc),V(c.Version)),async _=>{
            var (_,fresh)=await Context(true);
            if(!await store.EligibleAssetAsync(c.AssetId,true))throw new RuleException("InvalidRequestAsset");
            EquipmentRequest r;
            if(c.Id is {} id)
            {
                r=await store.FindAsync(id,fresh,true)??throw new RuleException("NotFound");Owner(r,fresh);r.Expect(c.Version);
                r.Edit(c.AssetId,purpose,c.FromUtc,c.DueUtc,clock.UtcNow);store.ExpectVersion(r,c.Version);
            }
            else {r=new(fresh.EmployeeId,c.AssetId,purpose,c.FromUtc,c.DueUtc,clock.UtcNow);store.Add(r);}
            audit.Stage(actor.UserId,"RequestDraftSaved","EquipmentRequest",r.Id);return new(r.Id,null,"Request");
        });
    }
    public Task<OperationResult> SubmitAsync(RequestActionCommand c)=>Transition(c,"Submit");
    public Task<OperationResult> CancelAsync(RequestActionCommand c)=>Transition(c,"Cancel");
    public Task<OperationResult> DecideAsync(RequestActionCommand c)=>Transition(c,"Decide");
    private async Task<OperationResult> Transition(RequestActionCommand c,string action)
    {
        var (actor,scope)=await Context(true,action=="Decide");
        var facts=await store.FindAsync(c.Id,scope)??throw new RuleException("NotFound");
        if(action=="Decide")Reviewer(facts,scope);else Owner(facts,scope);
        var reason=EquipmentRequest.Text(c.Reason,action=="Cancel"||(action=="Decide"&&!c.Approve));
        return await executor.ExecuteResultAsync(Operation(actor,action,c.OperationKey,c.Id.ToString("D"),V(c.Version),reason,c.Approve.ToString()),async _=>{
            var (_,fresh)=await Context(true,action=="Decide");
            var r=await store.FindAsync(c.Id,fresh,true)??throw new RuleException("NotFound");r.Expect(c.Version);
            if(action=="Decide")Reviewer(r,fresh);else Owner(r,fresh);
            if(action=="Submit")
            {
                if(!await store.EligibleAssetAsync(r.AssetId,true))throw new RuleException("InvalidRequestAsset");
                r.Submit(fresh.DepartmentId,clock.UtcNow);
            }
            else if(action=="Cancel")r.Cancel(reason,clock.UtcNow);
            else
            {
                var decision=new ApprovalDecision(r,fresh.EmployeeId,actor.UserId,c.Approve,reason,clock.UtcNow);
                r.Decide(c.Approve,clock.UtcNow);store.Add(decision);
            }
            store.ExpectVersion(r,c.Version);
            audit.Stage(actor.UserId,action=="Decide"?(c.Approve?"RequestApproved":"RequestRejected"):"Request"+(action=="Submit"?"Submitted":"Cancelled"),"EquipmentRequest",r.Id,reason);
            return new(r.Id,null,"Request");
        });
    }
}
