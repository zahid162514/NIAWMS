using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Requests;
using NIAWMS.Application.Catalog;

using NIAWMS.Application.Identity;
using NIAWMS.Application.Inventory;
using NIAWMS.Application.Maintenance;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Application.Custody;
public sealed class CustodyService(ICustodyStore store,IRequestStore requests,ICatalogStore catalog,IReferenceGuard guard,IMaintenanceOperations maintenance,
    IIdempotentExecutor executor,ICurrentActor current,IAuditWriter audit,IClock clock):ICustodyService
{
    private async Task<(ActorContext Actor,RequestScope Scope)> Context(bool write=false)
    {
        var actor=await current.RequireAsync();
        if(!actor.Permissions.Contains(CustodyPermissions.Read)||(write&&(!actor.Permissions.Contains(CustodyPermissions.Operate)||!actor.MfaSatisfied)))throw new RuleException("Forbidden");
        var person=await requests.PersonAsync(actor.UserId)??throw new RuleException("ActiveEmployeeRequired");
        if(person.Id!=actor.EmployeeId)throw new RuleException("Forbidden");
        return(actor,new(person.Id,person.DepartmentId,actor.Permissions.Contains(CustodyPermissions.All),actor.Permissions.Contains(CustodyPermissions.Department)));
    }
    private static OperationRequest Operation(ActorContext actor,string name,Guid key,params string?[] fields)
    => StockPayload.CreateRequest(actor, "Custody." + name + ".v1", key, fields);
    private static string V(byte[] value)=>Convert.ToBase64String(value);
    public async Task<Page<CustodyRow>> ListAsync(CustodySearch search)
    {var(_,scope)=await Context();return await store.ListAsync(search with{Page=Math.Clamp(search.Page,1,10000)},scope,clock.UtcNow);}
    public async Task<Page<RequestRow>> ApprovedAsync(int page=1,Guid? assetId=null)
    {await Context(true);return await store.ApprovedAsync(Math.Clamp(page,1,10000),assetId);}
    public async Task<CustodyLookup> LookupAsync(string tag)
    {
        var(actor,scope)=await Context();var asset=await catalog.AssetByTagAsync(OrganizationRules.NormalizeCode(tag))??throw new RuleException("NotFound");
        var custody=await store.OpenCustodyIdAsync(asset.Id,scope);var operate=actor.Permissions.Contains(CustodyPermissions.Operate)&&actor.MfaSatisfied;
        if(custody is null&&!operate)throw new RuleException("NotFound");
        return new(asset.Id,custody,operate);
    }
    public async Task<CustodyDetails> DetailsAsync(Guid id)
    {
        var(actor,scope)=await Context();var data=await store.DetailsAsync(id,scope)??throw new RuleException("NotFound");
        return data with{CanReturn=data.Custody.ClosedAtUtc is null&&actor.Permissions.Contains(CustodyPermissions.Operate)&&actor.MfaSatisfied};
    }
    public async Task<IReadOnlyList<LocationChoice>> LocationsAsync(){await Context(true);return await store.LocationsAsync();}
    private async Task<List<string>> Blockers(EquipmentRequest r,Asset asset,AssetReferences refs)
    {
        var result=new List<string>();
        if(r.State!=RequestState.Approved)result.Add("InvalidRequestState");
        if(clock.UtcNow<r.RequiredFromUtc)result.Add("RequestNotStarted");
        if(clock.UtcNow>=r.ExpectedReturnUtc)result.Add("RequestExpired");
        var requester=await store.RequesterAsync(r.RequesterEmployeeId);
        if(requester is null)result.Add("RequesterInactive");else if(requester.DepartmentId!=r.DepartmentIdAtSubmission)result.Add("RequesterDepartmentChanged");
        if(!refs.ItemActive||!refs.CategoryActive||refs.TrackingType!=TrackingType.Serialized)result.Add("ActiveItemRequired");
        if(!refs.LocationActive||!refs.WarehouseActive)result.Add("ActiveLocationRequired");
        if(!asset.IsActive||asset.ServiceStatus!=ServiceStatus.InService||asset.Condition is not (AssetCondition.Good or AssetCondition.Fair))result.Add("AssetNotEligible");
        if(await maintenance.HasOpenFaultsAsync(asset.Id))result.Add("AssetHasOpenFault");
        if(await store.HasOpenCustodyAsync(asset.Id))result.Add("AssetAlreadyIssued");
        return result;
    }
    public async Task<IssuePreparation> PrepareAsync(Guid requestId)
    {
        var(_,scope)=await Context(true);var r=await requests.FindAsync(requestId,scope)??throw new RuleException("NotFound");
        var asset=await store.AssetAsync(r.AssetId)??throw new RuleException("NotFound");var refs=await store.ReferencesAsync(asset.Id)??throw new RuleException("NotFound");
        var detail=await requests.DetailsAsync(r.Id,scope)??throw new RuleException("NotFound");
        return new(r,asset,detail.Requester,detail.Department,await Blockers(r,asset,refs),await store.OpenCustodyIdAsync(asset.Id,scope));
    }
    private async Task<Asset> GuardedAsset(Guid assetId,AssetReferences before,byte[] version,Guid? receiving=null)
    {
        await guard.GuardAsync([before.CategoryId],[before.ItemId],[before.WarehouseId],[before.LocationId]);
        var asset=await store.AssetAsync(assetId,true)??throw new RuleException("NotFound");CatalogRules.RequireVersion(asset.RowVersion,version);
        var after=await store.ReferencesAsync(assetId,receiving)??throw new RuleException("NotFound");
        if(after.ItemId!=before.ItemId||after.CategoryId!=before.CategoryId||after.WarehouseId!=before.WarehouseId||after.LocationId!=before.LocationId)throw new RuleException("Conflict");
        if(receiving is not null&&(!after.LocationActive||!after.WarehouseActive))throw new RuleException("ActiveLocationRequired");
        return asset;
    }
    public async Task<OperationResult> CheckoutAsync(CheckoutAssetCommand c)
    {
        var(actor,scope)=await Context(true);var facts=await requests.FindAsync(c.RequestId,scope)??throw new RuleException("NotFound");
        if(facts.AssetId!=c.ScannedAssetId)throw new RuleException("WrongScannedAsset");
        var before=await store.ReferencesAsync(facts.AssetId)??throw new RuleException("NotFound");
        return await executor.ExecuteResultAsync(Operation(actor,"Checkout",c.OperationKey,c.RequestId.ToString("D"),c.ScannedAssetId.ToString("D"),c.ConditionOut.ToString(),V(c.RequestVersion),V(c.AssetVersion)),async _=>{
            var(freshActor,freshScope)=await Context(true);var asset=await GuardedAsset(facts.AssetId,before,c.AssetVersion);
            var r=await requests.FindAsync(c.RequestId,freshScope,true)??throw new RuleException("NotFound");r.Expect(c.RequestVersion);
            if(r.AssetId!=c.ScannedAssetId)throw new RuleException("WrongScannedAsset");
            var refs=await store.ReferencesAsync(asset.Id)??throw new RuleException("NotFound");var blockers=await Blockers(r,asset,refs);
            if(blockers.Count>0)throw new RuleException(blockers[0]);asset.RequireCheckout(c.ConditionOut);
            var checkout=new Checkout(r,freshActor.UserId,c.ConditionOut,clock.UtcNow);var custody=new AssetCustody(checkout);
            r.Issue(clock.UtcNow);requests.ExpectVersion(r,c.RequestVersion);asset.RecordHandover(c.ConditionOut,clock.UtcNow);store.Touch(asset,c.AssetVersion);
            store.Add(checkout);store.Add(custody);audit.Stage(freshActor.UserId,"AssetCheckedOut","Asset",asset.Id);
            audit.Stage(freshActor.UserId,"RequestIssued","EquipmentRequest",r.Id);return new(custody.Id,null,"Custody");
        });
    }
    public async Task<OperationResult> ReturnAsync(ReturnAssetCommand c)
    {
        var(actor,scope)=await Context(true);var facts=await store.FindAsync(c.CustodyId,scope)??throw new RuleException("NotFound");
        if(facts.AssetId!=c.ScannedAssetId)throw new RuleException("WrongScannedAsset");
        var before=await store.ReferencesAsync(facts.AssetId,c.ReceivingLocationId)??throw new RuleException("ActiveLocationRequired");
        var notes=CatalogRules.Text(c.InspectionNotes,500);var missing=CatalogRules.Text(c.MissingComponents,500,false);
        return await executor.ExecuteResultAsync(Operation(actor,"Return",c.OperationKey,c.CustodyId.ToString("D"),c.ScannedAssetId.ToString("D"),c.ReceivingLocationId.ToString("D"),c.ConditionIn.ToString(),missing,c.Inspection.ToString(),notes,c.PhysicalReceived.ToString(),V(c.CustodyVersion),V(c.AssetVersion),V(c.RequestVersion)),async _=>{
            var(freshActor,freshScope)=await Context(true);var asset=await GuardedAsset(facts.AssetId,before,c.AssetVersion,c.ReceivingLocationId);
            var checkout=await store.CheckoutAsync(facts.CheckoutId)??throw new RuleException("NotFound");
            var r=await requests.FindAsync(checkout.RequestId,freshScope,true)??throw new RuleException("NotFound");r.Expect(c.RequestVersion);
            var custody=await store.FindAsync(c.CustodyId,freshScope,true)??throw new RuleException("NotFound");
            if(custody.AssetId!=c.ScannedAssetId)throw new RuleException("WrongScannedAsset");
            var record=new ReturnRecord(custody,c.ReceivingLocationId,freshActor.UserId,c.ConditionIn,missing,c.Inspection,notes,c.PhysicalReceived,clock.UtcNow);
            custody.Close(c.CustodyVersion,clock.UtcNow);store.ExpectVersion(custody,c.CustodyVersion);store.Add(record);
            r.RecordReturn(clock.UtcNow);audit.Stage(freshActor.UserId,"RequestReturned","EquipmentRequest",r.Id);
            r.Close(clock.UtcNow);requests.ExpectVersion(r,c.RequestVersion);audit.Stage(freshActor.UserId,"RequestClosed","EquipmentRequest",r.Id);
            asset.RecordPhysicalReturn(c.ConditionIn,c.ReceivingLocationId,record.RequiresFault,await maintenance.HasOpenFaultsAsync(asset.Id),clock.UtcNow);
            if(record.RequiresFault)await maintenance.StageReturnFaultAsync(asset,record,freshActor);
            store.Touch(asset,c.AssetVersion);audit.Stage(freshActor.UserId,"AssetReturned","Asset",asset.Id,notes);return new(custody.Id,null,"Custody");
        });
    }
}
