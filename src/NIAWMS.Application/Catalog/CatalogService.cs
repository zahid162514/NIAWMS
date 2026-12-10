using NIAWMS.Application.Common.Abstractions;
using NIAWMS.Application.Common.Auditing;
using NIAWMS.Application.Common.Authorization;
using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Common.Transactions;
using NIAWMS.Application.Identity;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Application.Catalog;

public sealed class CatalogService(ICatalogStore store,IUnitOfWork unit,ICurrentActor current,IAuditWriter audit,IClock clock) : ICatalogService
{
    private async Task<ActorContext> AuthorizeAsync(bool write=false)
    {
        var actor=await current.RequireAsync();
        if(!actor.Permissions.Contains(write ? CatalogPermissions.Manage : CatalogPermissions.Read)
            || (write && (!actor.MfaSatisfied || actor.EmployeeId is null))) throw new RuleException("Forbidden");
        return actor;
    }
    private static int PageNumber(int page) => Math.Clamp(page,1,10000);
    public async Task<CatalogLookups> LookupsAsync()
    {
        var actor=await AuthorizeAsync(); var data=await store.LookupsAsync();
        return data with { CanManage=actor.Permissions.Contains(CatalogPermissions.Manage) && actor.MfaSatisfied && actor.EmployeeId is not null };
    }
    public async Task<Page<ItemRow>> ItemsAsync(ItemSearch search)
    {
        await AuthorizeAsync();
        if(search.TrackingType is {} tracking && !Enum.IsDefined(tracking)) throw new RuleException("InvalidTrackingType");
        return await store.ItemsAsync(search with { Term=CatalogRules.Text(search.Term,100,false),Page=PageNumber(search.Page) });
    }
    public async Task<ItemRow> ItemAsync(Guid id)
    {
        await AuthorizeAsync(); var item=await store.ItemAsync(id) ?? throw new RuleException("NotFound");
        var category=await store.CategoryAsync(item.CategoryId) ?? throw new RuleException("NotFound");
        return new(item.Id,item.Code,item.Name,item.CategoryId,category.Name,item.TrackingType,item.UnitCode,item.IsActive,Convert.ToBase64String(item.RowVersion))
        { TrackingLocked=await store.ItemHasReferencesAsync(item.Id) };
    }
    public async Task<Page<AssetRow>> AssetsAsync(AssetSearch search)
    {
        await AuthorizeAsync();
        return await store.AssetsAsync(search with { Term=CatalogRules.Text(search.Term,100,false),Page=PageNumber(search.Page) });
    }
    public async Task<Guid> ResolveTagAsync(string tag)
    {
        await AuthorizeAsync(); var asset=await store.AssetByTagAsync(OrganizationRules.NormalizeCode(tag));
        return asset?.Id ?? throw new RuleException("NotFound");
    }
    public async Task<AssetDetails> AssetAsync(Guid id)
    {
        var actor=await AuthorizeAsync(); var asset=await store.AssetAsync(id) ?? throw new RuleException("NotFound");
        var item=await store.ItemAsync(asset.CatalogItemId) ?? throw new RuleException("NotFound");
        var summary=new AssetRow(asset.Id,asset.AssetTag,item.Name,asset.Make,asset.Model,asset.IsActive,asset.ServiceStatus);
        var privileged=actor.Permissions.Contains(CatalogPermissions.History);
        var location=privileged ? (await store.LocationAsync(asset.LastStorageLocationId))?.Name : null;
        return new(summary,item.Id,privileged?asset.SerialNumber:null,privileged?asset.Condition.ToString():null,location,
            actor.Permissions.Contains(CatalogPermissions.Manage)?Convert.ToBase64String(asset.RowVersion):null,
            actor.Permissions.Contains(CatalogPermissions.Manage) && actor.MfaSatisfied && actor.EmployeeId is not null,
            privileged?await store.HistoryAsync(id):[])
        {Use=await store.UseAsync(id,actor.EmployeeId,actor.Permissions.Contains("Custody.ReadAll"),actor.Permissions.Contains("Custody.ReadDepartment"))};
    }
    public async Task<Guid> SaveMasterAsync(SaveMasterCommand command)
    {
        var actor=await AuthorizeAsync(true); var code=OrganizationRules.NormalizeCode(command.Code);
        if(!Enum.IsDefined(command.Kind)) throw new RuleException("InvalidMasterType");
        if(command.Id is null && !command.IsActive) throw new RuleException("NewRecordMustBeActive");
        return await unit.ExecuteAsync(async()=>
        {
            CatalogMaster entity;
            await store.GuardAsync(command.Kind==MasterKind.Category && command.Id is {} c?[c]:[],[],
                command.Kind==MasterKind.Warehouse && command.Id is {} w?[w]:command.WarehouseId is {} parent?[parent]:[],
                command.Kind==MasterKind.Location && command.Id is {} l?[l]:[]);
            if(await store.CodeExistsAsync(command.Kind,code,command.Id,command.WarehouseId)) throw new RuleException("DuplicateCode");
            if(command.Kind==MasterKind.Category)
            {
                entity=command.Id is {} id ? await store.CategoryAsync(id) ?? throw new RuleException("NotFound") : new Category(code,command.Name,clock.UtcNow);
                if(!command.IsActive && await store.CategoryHasActiveItemsAsync(entity.Id)) throw new RuleException("CategoryHasActiveItems");
                if(command.Id is null) store.Add((Category)entity);
            }
            else if(command.Kind==MasterKind.Warehouse)
            {
                if(command.Id is null && await store.WarehouseCountAsync()>0) throw new RuleException("PilotWarehouseAlreadyExists");
                entity=command.Id is {} id ? await store.WarehouseAsync(id) ?? throw new RuleException("NotFound") : new Warehouse(code,command.Name,clock.UtcNow);
                if(!command.IsActive && await store.WarehouseHasLocationsAsync(entity.Id)) throw new RuleException("WarehouseHasLocations");
                if(command.Id is null) store.Add((Warehouse)entity);
            }
            else
            {
                var warehouse=await store.WarehouseAsync(command.WarehouseId ?? Guid.Empty);
                if(warehouse is not {IsActive:true}) throw new RuleException("ActiveWarehouseRequired");
                entity=command.Id is {} id ? await store.LocationAsync(id) ?? throw new RuleException("NotFound") : new StorageLocation(warehouse.Id,code,command.Name,clock.UtcNow);
                if(((StorageLocation)entity).WarehouseId!=warehouse.Id) throw new RuleException("WarehouseIsImmutable");
                if(!command.IsActive && await store.LocationHasActiveAssetsAsync(entity.Id)) throw new RuleException("LocationHasActiveAssets");
                if(!command.IsActive && await store.LocationHasStockAsync(entity.Id)) throw new RuleException("LocationHoldsStock");
                if(command.Id is null) store.Add((StorageLocation)entity);
            }
            if(command.Id is not null)
            {
                entity.Update(code,command.Name,command.IsActive,command.Version,clock.UtcNow);
                store.ExpectVersion(entity,command.Version);
            }
            else if(!command.IsActive) throw new RuleException("NewRecordMustBeActive");
            audit.Stage(actor.UserId,"MasterSaved",command.Kind.ToString(),entity.Id);
            return entity.Id;
        });
    }
    public async Task<Guid> SaveItemAsync(SaveItemCommand command)
    {
        var actor=await AuthorizeAsync(true); var code=OrganizationRules.NormalizeCode(command.Code);
        if(command.Id is null && !command.IsActive) throw new RuleException("NewRecordMustBeActive");
        return await unit.ExecuteAsync(async()=>
        {
            await store.GuardAsync([command.CategoryId],command.Id is {} itemId?[itemId]:[],[],[]);
            if(await store.CategoryAsync(command.CategoryId) is not {IsActive:true}) throw new RuleException("ActiveCategoryRequired");
            if(await store.ItemCodeExistsAsync(code,command.Id)) throw new RuleException("DuplicateCode");
            var item=command.Id is {} id ? await store.ItemAsync(id) ?? throw new RuleException("NotFound")
                : new CatalogItem(code,command.Name,command.CategoryId,command.TrackingType,command.UnitCode,clock.UtcNow);
            if(command.Id is not null)
            {
                item.Edit(code,command.Name,command.CategoryId,command.TrackingType,command.UnitCode,command.IsActive,
                    await store.ItemHasReferencesAsync(item.Id),command.Version,clock.UtcNow);
                store.ExpectVersion(item,command.Version);
            }
            else { if(!command.IsActive) throw new RuleException("NewRecordMustBeActive"); store.Add(item); }
            audit.Stage(actor.UserId,"CatalogItemSaved","CatalogItem",item.Id); return item.Id;
        });
    }
    public async Task<Guid> RegisterAssetAsync(RegisterAssetCommand command)
    {
        var actor=await AuthorizeAsync(true);
        return await unit.ExecuteAsync(()=>StageAssetRegistrationAsync(store,audit,clock,actor,command));
    }
    // Shared staging operation. Caller owns the transaction, receipt and provenance.
    public static async Task<Guid> StageAssetRegistrationAsync(ICatalogStore store,IAuditWriter audit,IClock clock,ActorContext actor,RegisterAssetCommand command)
    {
        if(!actor.Permissions.Contains(CatalogPermissions.Manage)||!actor.MfaSatisfied||actor.EmployeeId is null)throw new RuleException("Forbidden");
        var tag=OrganizationRules.NormalizeCode(command.Tag);
        await store.GuardAsync([],[command.ItemId],[],[command.LocationId]);
        var item=await store.ItemAsync(command.ItemId);
        if(item is not {IsActive:true}||await store.CategoryAsync(item.CategoryId) is not {IsActive:true})throw new RuleException("ActiveItemRequired");
        var location=await store.LocationAsync(command.LocationId);
        if(location is not {IsActive:true}||await store.WarehouseAsync(location.WarehouseId) is not {IsActive:true})throw new RuleException("ActiveLocationRequired");
        if(await store.AssetByTagAsync(tag) is not null)throw new RuleException("DuplicateTag");
        var asset=new Asset(tag,item.Id,item.TrackingType,command.SerialNumber,command.Make,command.Model,location.Id,command.Condition,clock.UtcNow);
        store.Add(asset);audit.Stage(actor.UserId,"AssetRegistered","Asset",asset.Id);return asset.Id;
    }
    public async Task EditAssetAsync(EditAssetCommand command)
    {
        var actor=await AuthorizeAsync(true);
        await unit.ExecuteAsync(async()=>
        {
            var asset=await store.AssetAsync(command.Id) ?? throw new RuleException("NotFound");
            asset.Edit(command.SerialNumber,command.Make,command.Model,command.Version,clock.UtcNow);
            store.ExpectVersion(asset,command.Version); audit.Stage(actor.UserId,"AssetDetailsEdited","Asset",asset.Id); return true;
        });
    }
    public async Task DeactivateAssetAsync(Guid id,byte[] version,string reason)
    {
        var actor=await AuthorizeAsync(true); reason=CatalogRules.Text(reason,500);
        await unit.ExecuteAsync(async()=>
        {
            var asset=await store.AssetAsync(id) ?? throw new RuleException("NotFound");
            var use=await store.UseAsync(id,actor.EmployeeId,true,false);
            if(use.HasOpenCustody||use.HasOpenFault)throw new RuleException("AssetHasOpenOperations");
            asset.Deactivate(version,clock.UtcNow); store.ExpectVersion(asset,version);
            audit.Stage(actor.UserId,"AssetArchived","Asset",asset.Id,reason); return true;
        });
    }
}
