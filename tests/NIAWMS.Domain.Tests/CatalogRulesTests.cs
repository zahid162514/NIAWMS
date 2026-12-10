using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Organization;
namespace NIAWMS.Domain.Tests;

public sealed class CatalogRulesTests
{
    private static readonly DateTimeOffset Now=DateTimeOffset.Parse("2026-11-14T00:00:00Z");
    private static readonly byte[] Version=BitConverter.GetBytes(1L);
    [Theory][InlineData(" cam-001 ","CAM-001")][InlineData("it_001","IT_001")]
    public void AssetIdentityIsCanonical(string tag,string expected)=>Assert.Equal(expected,NewAsset(tag).AssetTag);
    [Fact] public void QuantityItemCannotCreateSerializedAsset()=>Assert.Throws<RuleException>(()=>new Asset("CABLE-1",Guid.NewGuid(),TrackingType.Quantity,null,"Demo","Cable",Guid.NewGuid(),AssetCondition.Good,Now));
    [Theory][InlineData(AssetCondition.Damaged)][InlineData(AssetCondition.MissingComponents)]
    public void DamagedRegistrationStartsUnavailable(AssetCondition condition)=>Assert.Equal(ServiceStatus.Unavailable,NewAsset(condition:condition).ServiceStatus);
    [Theory][InlineData("KG",TrackingType.Serialized)][InlineData("BOX",TrackingType.Quantity)][InlineData("EA",(TrackingType)99)]
    public void UnitAndTrackingTypeAreValidated(string unit,TrackingType type)=>Assert.Throws<RuleException>(()=>new CatalogItem("X","Item",Guid.NewGuid(),type,unit,Now));
    [Fact] public void ReferencedItemCannotChangeTrackingModel()
    {
        var item=new CatalogItem("CAMERA","Camera",Guid.NewGuid(),TrackingType.Serialized,"EA",Now){RowVersion=Version};
        Assert.Throws<RuleException>(()=>item.Edit("CAMERA","Camera",item.CategoryId,TrackingType.Quantity,"EA",true,true,Version,Now));
        Assert.Equal(TrackingType.Serialized,item.TrackingType);
    }
    [Fact] public void ReferencedQuantityItemCannotChangeUnit()
    {
        var item=new CatalogItem("CABLE","Cable",Guid.NewGuid(),TrackingType.Quantity,"M",Now){RowVersion=Version};
        Assert.Throws<RuleException>(()=>item.Edit("CABLE","Cable",item.CategoryId,TrackingType.Quantity,"EA",true,true,Version,Now));
    }
    [Fact] public void UnreferencedTrackingModelCanBeCorrected()
    {
        var item=new CatalogItem("X","Item",Guid.NewGuid(),TrackingType.Quantity,"EA",Now){RowVersion=Version};
        item.Edit("X","Item",item.CategoryId,TrackingType.Serialized,"EA",true,false,Version,Now);
        Assert.Equal(TrackingType.Serialized,item.TrackingType);
    }
    [Fact] public void StaleOrMissingVersionsCannotEditAsset()
    {
        var asset=NewAsset(); asset.RowVersion=Version;
        Assert.Throws<RuleException>(()=>asset.Edit(null,"Changed","Changed",[],Now));
        Assert.Throws<RuleException>(()=>asset.Edit(null,"Changed","Changed",BitConverter.GetBytes(2L),Now));
        Assert.Equal("Demo",asset.Make);
    }
    [Fact] public void CatalogIdentityCannotBeRenamed()
    {
        var category=new Category("IT","IT",Now){RowVersion=Version};
        Assert.Throws<RuleException>(()=>category.Update("BROADCAST","IT",true,Version,Now));
    }
    [Fact] public void ArchiveKeepsIdentityAndBlocksFurtherDetailEdits()
    {
        var asset=NewAsset();asset.RowVersion=Version;asset.Deactivate(Version,Now);
        Assert.False(asset.IsActive);Assert.Equal("CAM-1",asset.AssetTag);
        Assert.Throws<RuleException>(()=>asset.Edit(null,"Changed","Changed",Version,Now));
    }
    [Fact] public void ServiceHoldCannotBeBypassedByArchive()
    {
        var asset=NewAsset(condition:AssetCondition.Damaged);asset.RowVersion=Version;
        Assert.Throws<RuleException>(()=>asset.Deactivate(Version,Now));
    }
    private static Asset NewAsset(string tag="CAM-1",AssetCondition condition=AssetCondition.Good)=>new(tag,Guid.NewGuid(),TrackingType.Serialized,"SYNTHETIC","Demo","Camera",Guid.NewGuid(),condition,Now);
}
