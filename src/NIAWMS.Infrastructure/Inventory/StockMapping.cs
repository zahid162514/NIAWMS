using Microsoft.EntityFrameworkCore;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Inventory;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Inventory;

internal static class StockMapping
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<StockBalance>(e=>{
            e.ToTable("StockBalances",t=>t.HasCheckConstraint("CK_StockBalance_Nonnegative","[Quantity]>=0"));
            e.HasKey(x=>x.Id);e.HasIndex(x=>new{x.CatalogItemId,x.StorageLocationId}).IsUnique().HasDatabaseName("UX_StockBalance_Item_Location");
            e.Property(x=>x.Quantity).HasPrecision(18,3);e.Property(x=>x.RowVersion).IsRowVersion();
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x=>x.CatalogItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StorageLocation>().WithMany().HasForeignKey(x=>x.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<OperationReceipt>(e=>{
            e.ToTable("OperationReceipts",t=>{
                t.HasCheckConstraint("CK_Operation_Key","[Key]<>'00000000-0000-0000-0000-000000000000'");
                t.HasCheckConstraint("CK_Operation_Result","([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND (([ResultKind] IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset','Asset') AND [ResultBalance] IS NULL) OR ([ResultKind] NOT IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset','Asset') AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)))");
                t.HasCheckConstraint("CK_Operation_Hash","LEN([PayloadHash])=64 AND [PayloadHash] NOT LIKE '%[^0-9A-F]%'");
            });
            e.HasKey(x=>x.Id);e.HasIndex(x=>new{x.ActorId,x.OperationName,x.Key}).IsUnique().HasDatabaseName("UX_OperationReceipt_Actor_Operation_Key");
            e.Property(x=>x.OperationName).HasMaxLength(80).IsRequired();e.Property(x=>x.PayloadHash).HasMaxLength(64).IsRequired();
            e.Property(x=>x.ResultBalance).HasPrecision(18,3);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<StockMovement>(e=>{
            e.ToTable("StockMovements",t=>{
                t.HasCheckConstraint("CK_Movement_Recipient","([Type]='Receipt' AND [RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NULL AND LEN([BusinessReference])>0 AND [CountId] IS NULL AND [AdjustmentId] IS NULL) OR ([Type]='Issue' AND LEN([Reason])>0 AND [CountId] IS NULL AND [AdjustmentId] IS NULL AND (([RecipientEmployeeId] IS NOT NULL AND [RecipientDepartmentId] IS NULL) OR ([RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NOT NULL))) OR ([Type]='Transfer' AND LEN([Reason])>0 AND [RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NULL AND [CountId] IS NULL AND [AdjustmentId] IS NULL) OR ([Type]='Adjustment' AND LEN([Reason])>0 AND [RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NULL AND (([CountId] IS NOT NULL AND [AdjustmentId] IS NULL) OR ([CountId] IS NULL AND [AdjustmentId] IS NOT NULL)))");
            });
            e.HasKey(x=>x.Id);e.HasIndex(x=>x.Reference).IsUnique();e.HasIndex(x=>x.OperationReceiptId).IsUnique();
            e.HasIndex(x=>new{x.PostedAtUtc,x.Id});
            e.Property(x=>x.Reference).HasMaxLength(40).IsRequired();e.Property(x=>x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x=>x.BusinessReference).HasMaxLength(100).IsRequired();e.Property(x=>x.Reason).HasMaxLength(500).IsRequired();
            e.HasOne<OperationReceipt>().WithMany().HasForeignKey(x=>x.OperationReceiptId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ActorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.RecipientEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Department>().WithMany().HasForeignKey(x=>x.RecipientDepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x=>x.Lines).WithOne().HasForeignKey(x=>x.MovementId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x=>x.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        model.Entity<StockMovementLine>(e=>{
            e.ToTable("StockMovementLines",t=>{
                t.HasCheckConstraint("CK_MovementLine_Quantity","[SignedQuantity]<>0 AND [BalanceAfter]>=0");
                t.HasCheckConstraint("CK_MovementLine_Unit","[UnitCode] IN ('EA','M','KG','L') AND ([UnitCode]<>'EA' OR [SignedQuantity]=ROUND([SignedQuantity],0))");
            });
            e.HasKey(x=>x.Id);e.Property(x=>x.SignedQuantity).HasPrecision(18,3);e.Property(x=>x.BalanceAfter).HasPrecision(18,3);
            e.Property(x=>x.UnitCode).HasMaxLength(8).IsRequired();
            e.HasIndex(x=>new{x.CatalogItemId,x.StorageLocationId,x.MovementId});
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x=>x.CatalogItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StorageLocation>().WithMany().HasForeignKey(x=>x.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

