using NIAWMS.Application.Common.Pagination;
using NIAWMS.Application.Catalog;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;
using NIAWMS.TestSupport;
namespace NIAWMS.Application.Tests;

public sealed class CatalogServiceTests
{
    private readonly SyntheticWorkspace data=new();
    private readonly FixedActor actor=new("WarehouseOperator");
    private CatalogService Service=>new(data,data,actor,data,data);
    [Fact] public async Task EditorLockFactIncludesArchivedReferencesWhileListDoesNotPretendToLoadIt()
    {
        var asset=data.Assets.Values.First();
        await Service.DeactivateAssetAsync(asset.Id,asset.RowVersion,"Synthetic archive");
        Assert.True((await Service.ItemAsync(asset.CatalogItemId)).TrackingLocked);
        var quantity=data.Items.Values.Single(x=>x.Code=="HDMI");Assert.False((await Service.ItemAsync(quantity.Id)).TrackingLocked);
        Assert.All((await Service.ItemsAsync(new())).Rows,x=>Assert.Null(x.TrackingLocked));
    }
    [Fact] public async Task NormalizedDuplicateTagIsRejectedWithoutNewAsset()
    {
        var item=data.Items.Values.First(x=>x.Code=="CAMERA");var location=data.Locations.Values.First();var count=data.Assets.Count;
        var error=await Assert.ThrowsAsync<RuleException>(()=>Service.RegisterAssetAsync(new(item.Id," cam-001 ",null,"Demo","Duplicate",location.Id,AssetCondition.Good)));
        Assert.Equal("DuplicateTag",error.Code);Assert.Equal(count,data.Assets.Count);
    }
    [Theory][InlineData("Employee")][InlineData("Auditor")][InlineData("DepartmentManager")][InlineData("SystemAdministrator")]
    public async Task NonWarehouseRolesCannotWriteEvenWithForgedData(string role)
    {
        actor.Actor=FixedActor.ForRole(role);
        await Assert.ThrowsAsync<RuleException>(()=>Service.SaveMasterAsync(new(MasterKind.Category,null,"FORGED","Forged",true,null,[])));
        Assert.DoesNotContain(data.Categories.Values,x=>x.Code=="FORGED");
    }
    [Fact] public async Task ManagementRequiresMfaAndEmployeeLink()
    {
        actor.Actor=actor.Actor with {MfaSatisfied=false};
        Assert.False((await Service.LookupsAsync()).CanManage);
        await Assert.ThrowsAsync<RuleException>(()=>Service.SaveMasterAsync(new(MasterKind.Category,null,"NEW","New",true,null,[])));
        actor.Actor=FixedActor.ForRole("WarehouseOperator") with {EmployeeId=null};
        Assert.False((await Service.LookupsAsync()).CanManage);
        Assert.False((await Service.AssetAsync(data.Assets.Keys.First())).CanManage);
        await Assert.ThrowsAsync<RuleException>(()=>Service.SaveMasterAsync(new(MasterKind.Category,null,"NEW","New",true,null,[])));
    }
    [Fact] public async Task BasicEmployeeProjectionDoesNotRevealPrivateDetailsOrHistory()
    {
        var asset=data.Assets.Values.First();data.Stage(actor.Actor.UserId,"Private inspection","Asset",asset.Id,"Private notes");
        actor.Actor=FixedActor.ForRole("Employee");var detail=await Service.AssetAsync(asset.Id);
        Assert.Null(detail.SerialNumber);Assert.Null(detail.Condition);Assert.Null(detail.Location);Assert.Null(detail.Version);Assert.Empty(detail.History);Assert.False(detail.CanManage);
    }
    [Fact] public async Task AuditorReadsHistoryButCannotEdit()
    {
        var asset=data.Assets.Values.First();data.Stage(actor.Actor.UserId,"Registered","Asset",asset.Id);
        actor.Actor=FixedActor.ForRole("Auditor");var detail=await Service.AssetAsync(asset.Id);
        Assert.NotNull(detail.SerialNumber);Assert.Single(detail.History);Assert.False(detail.CanManage);
    }
    [Fact] public async Task QuantityCatalogCannotRegisterAnAsset()
    {
        var item=data.Items.Values.Single(x=>x.Code=="HDMI");
        await Assert.ThrowsAsync<RuleException>(()=>Service.RegisterAssetAsync(new(item.Id,"HDMI-1",null,"Demo","Cable",data.Locations.Keys.First(),AssetCondition.Good)));
    }
    [Fact] public async Task LocationContainingActiveAssetsCannotDeactivate()
    {
        var location=data.Locations.Values.Single(x=>x.Code=="A");
        var error=await Assert.ThrowsAsync<RuleException>(()=>Service.SaveMasterAsync(new(MasterKind.Location,location.Id,location.Code,location.Name,false,location.WarehouseId,location.RowVersion)));
        Assert.Equal("LocationHasActiveAssets",error.Code);Assert.True(location.IsActive);
    }
    [Fact] public async Task ItemTrackingLockIncludesArchivedAssetReferences()
    {
        var item=data.Items.Values.Single(x=>x.Code=="CAMERA");var asset=data.Assets.Values.Single(x=>x.CatalogItemId==item.Id);
        await Service.DeactivateAssetAsync(asset.Id,asset.RowVersion,"Synthetic archive");
        await Assert.ThrowsAsync<RuleException>(()=>Service.SaveItemAsync(new(item.Id,item.Code,item.Name,item.CategoryId,TrackingType.Quantity,"EA",true,item.RowVersion)));
    }
    [Fact] public async Task ArchiveRemainsSearchableAndRetainsHistory()
    {
        var asset=data.Assets.Values.First();await Service.DeactivateAssetAsync(asset.Id,asset.RowVersion,"Synthetic archive");
        Assert.DoesNotContain((await Service.AssetsAsync(new())).Rows,x=>x.Id==asset.Id);
        Assert.Contains((await Service.AssetsAsync(new(IncludeArchived:true))).Rows,x=>x.Id==asset.Id);
        Assert.Contains((await Service.AssetAsync(asset.Id)).History,x=>x.Reason=="Synthetic archive");
    }
    [Fact] public async Task SequentialStaleFormIsRejectedInApplicationFlow()
    {
        var asset=data.Assets.Values.First();var old=asset.RowVersion.ToArray();
        await Service.EditAssetAsync(new(asset.Id,asset.SerialNumber,"Updated","Camera",old));
        var error=await Assert.ThrowsAsync<RuleException>(()=>Service.EditAssetAsync(new(asset.Id,asset.SerialNumber,"Overwritten","Camera",old)));
        Assert.Equal("Conflict",error.Code);Assert.Equal("Updated",asset.Make);
    }
    [Fact] public async Task DeactivatedItemBlocksRegistration()
    {
        var item=data.Items.Values.Single(x=>x.Code=="CAMERA");
        await Service.SaveItemAsync(new(item.Id,item.Code,item.Name,item.CategoryId,item.TrackingType,item.UnitCode,false,item.RowVersion));
        await Assert.ThrowsAsync<RuleException>(()=>Service.RegisterAssetAsync(new(item.Id,"CAM-NEW",null,"Demo","Camera",data.Locations.Keys.First(),AssetCondition.Good)));
    }
    [Fact] public async Task DeactivatedLocationBlocksRegistration()
    {
        var item=data.Items.Values.Single(x=>x.Code=="CAMERA");var location=data.Locations.Values.Single(x=>x.Code=="B");
        await Service.SaveMasterAsync(new(MasterKind.Location,location.Id,location.Code,location.Name,false,location.WarehouseId,location.RowVersion));
        await Assert.ThrowsAsync<RuleException>(()=>Service.RegisterAssetAsync(new(item.Id,"CAM-NEW",null,"Demo","Camera",location.Id,AssetCondition.Good)));
    }
    [Fact] public async Task SecondPilotWarehouseCannotBeCreated()=>await Assert.ThrowsAsync<RuleException>(()=>Service.SaveMasterAsync(new(MasterKind.Warehouse,null,"SECOND","Second",true,null,[])));
    [Fact] public async Task SearchIsBoundedAndNormalTagLookupWorks()
    {
        Assert.Equal(data.Assets.Values.Single(x=>x.AssetTag=="CAM-001").Id,await Service.ResolveTagAsync(" cam-001 "));
        Assert.Equal(1,(await Service.AssetsAsync(new(Page:-1))).Number);
        await Assert.ThrowsAsync<RuleException>(()=>Service.AssetsAsync(new(new string('X',101))));
    }
    [Theory][InlineData("http://localhost:7343")][InlineData("https://example.test/path")][InlineData("https://user:password@example.test")][InlineData("https://example.test/?next=x")]
    public void CanonicalQrOriginRejectsUnsafeConfiguration(string value)=>Assert.Throws<ArgumentException>(()=>new AssetLinkOptions(value));
    [Fact] public void QrUrlContainsOnlyCanonicalOriginAndAssetId()
    {
        var id=Guid.NewGuid();var links=new AssetLinkOptions("https://inventory.example.test");
        Assert.Equal($"https://inventory.example.test/assets/{id:D}",links.ForAsset(id));
    }
}
