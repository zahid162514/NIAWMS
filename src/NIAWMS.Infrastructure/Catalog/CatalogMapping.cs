using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NIAWMS.Domain.Catalog;

namespace NIAWMS.Infrastructure.Catalog;

internal static class CatalogMapping
{
    public static void Configure(ModelBuilder model)
    {
        model.Ignore<CatalogMaster>();
        Master(model.Entity<Category>(),"Categories");
        Master(model.Entity<Warehouse>(),"Warehouses");
        Master(model.Entity<StorageLocation>(),"StorageLocations");
        Master(model.Entity<CatalogItem>(),"CatalogItems");
        model.Entity<Category>().HasIndex(x=>x.Code).IsUnique();
        model.Entity<Warehouse>().HasIndex(x=>x.Code).IsUnique();
        model.Entity<StorageLocation>(e=>
        {
            e.HasIndex(x=>new{x.WarehouseId,x.Code}).IsUnique();
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x=>x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<CatalogItem>(e=>
        {
            e.HasIndex(x=>x.Code).IsUnique();
            e.Property(x=>x.UnitCode).HasMaxLength(8).IsRequired();
            e.Property(x=>x.TrackingType).HasConversion<string>().HasMaxLength(20);
            e.HasOne<Category>().WithMany().HasForeignKey(x=>x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable("CatalogItems",t=>t.HasCheckConstraint("CK_Item_TrackingUnit","([TrackingType]='Serialized' AND [UnitCode]='EA') OR ([TrackingType]='Quantity' AND [UnitCode] IN ('EA','M','KG','L'))"));
        });
        model.Entity<Asset>(e=>
        {
            e.Property(x=>x.AssetTag).HasMaxLength(64).IsRequired(); e.HasIndex(x=>x.AssetTag).IsUnique();
            e.Property(x=>x.SerialNumber).HasMaxLength(160).IsRequired();
            e.Property(x=>x.Make).HasMaxLength(160).IsRequired(); e.Property(x=>x.Model).HasMaxLength(160).IsRequired();
            e.Property(x=>x.RowVersion).IsRowVersion();
            e.Property(x=>x.Condition).HasConversion<string>().HasMaxLength(30);
            e.Property(x=>x.ServiceStatus).HasConversion<string>().HasMaxLength(30);
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x=>x.CatalogItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StorageLocation>().WithMany().HasForeignKey(x=>x.LastStorageLocationId).OnDelete(DeleteBehavior.Restrict);
        });
    }
    private static void Master<T>(EntityTypeBuilder<T> e,string table) where T:CatalogMaster
    {
        e.HasBaseType((Type?)null); e.ToTable(table); e.HasKey(x=>x.Id);
        e.Property(x=>x.Code).HasMaxLength(64).IsRequired();
        e.Property(x=>x.Name).HasMaxLength(160).IsRequired();
        e.Property(x=>x.RowVersion).IsRowVersion();
    }
}
