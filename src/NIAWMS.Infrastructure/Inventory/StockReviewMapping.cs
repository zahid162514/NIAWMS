using Microsoft.EntityFrameworkCore;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.Inventory;
using NIAWMS.Infrastructure.Persistence;

namespace NIAWMS.Infrastructure.Inventory;
internal static class StockReviewMapping
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<InventoryCount>(e=>{
            e.ToTable("InventoryCounts",t=>{
                t.HasCheckConstraint("CK_Count_Quantity","[SnapshotQuantity]>=0 AND ([CountedQuantity] IS NULL OR [CountedQuantity]>=0)");
                t.HasCheckConstraint("CK_Count_Unit","[UnitCode] IN ('EA','M','KG','L') AND ([UnitCode]<>'EA' OR ([SnapshotQuantity]=ROUND([SnapshotQuantity],0) AND ([CountedQuantity] IS NULL OR [CountedQuantity]=ROUND([CountedQuantity],0))))");
                t.HasCheckConstraint("CK_Count_SnapshotVersion","DATALENGTH([SnapshotRowVersion])=8");
                t.HasCheckConstraint("CK_Count_Independent","[ReviewerId] IS NULL OR [ReviewerId]<>[CounterId]");
                t.HasCheckConstraint("CK_Count_State","([State]='Draft' AND [CountedQuantity] IS NULL AND [SubmittedAtUtc] IS NULL AND [ReviewerId] IS NULL AND [DecidedAtUtc] IS NULL) OR ([State]='Submitted' AND [CountedQuantity] IS NOT NULL AND [SubmittedAtUtc] IS NOT NULL AND LEN([Reason])>0 AND [ReviewerId] IS NULL AND [DecidedAtUtc] IS NULL) OR ([State] IN ('Posted','Rejected') AND [CountedQuantity] IS NOT NULL AND [SubmittedAtUtc] IS NOT NULL AND LEN([Reason])>0 AND [ReviewerId] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL AND LEN([DecisionReason])>0) OR ([State]='Cancelled' AND [ReviewerId] IS NULL AND [DecidedAtUtc] IS NOT NULL AND LEN([DecisionReason])>0)");
            });
            e.HasKey(x=>x.Id);e.Property(x=>x.UnitCode).HasMaxLength(8).IsRequired();
            e.Property(x=>x.SnapshotQuantity).HasPrecision(18,3);e.Property(x=>x.CountedQuantity).HasPrecision(18,3);
            e.Property(x=>x.SnapshotRowVersion).HasMaxLength(8).IsRequired();e.Property(x=>x.RowVersion).IsRowVersion();
            e.Property(x=>x.State).HasConversion<string>().HasMaxLength(20);e.Property(x=>x.Reason).HasMaxLength(500).IsRequired();e.Property(x=>x.DecisionReason).HasMaxLength(500).IsRequired();
            e.HasIndex(x=>new{x.State,x.OpenedAtUtc});e.HasIndex(x=>x.CounterId);
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x=>x.CatalogItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StorageLocation>().WithMany().HasForeignKey(x=>x.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.CounterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ReviewerId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AdjustmentProposal>(e=>{
            e.ToTable("AdjustmentProposals",t=>{
                t.HasCheckConstraint("CK_Adjustment_Delta","[Delta]<>0 AND LEN([Reason])>0");
                t.HasCheckConstraint("CK_Adjustment_Unit","[UnitCode] IN ('EA','M','KG','L') AND ([UnitCode]<>'EA' OR [Delta]=ROUND([Delta],0))");
                t.HasCheckConstraint("CK_Adjustment_Independent","[ReviewerId] IS NULL OR [ReviewerId]<>[ProposerId]");
                t.HasCheckConstraint("CK_Adjustment_State","([State]='Submitted' AND [ReviewerId] IS NULL AND [DecidedAtUtc] IS NULL) OR ([State] IN ('Posted','Rejected') AND [ReviewerId] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL AND LEN([DecisionReason])>0)");
            });
            e.HasKey(x=>x.Id);e.Property(x=>x.UnitCode).HasMaxLength(8).IsRequired();e.Property(x=>x.Delta).HasPrecision(18,3);
            e.Property(x=>x.Reason).HasMaxLength(500).IsRequired();e.Property(x=>x.DecisionReason).HasMaxLength(500).IsRequired();
            e.Property(x=>x.State).HasConversion<string>().HasMaxLength(20);e.Property(x=>x.RowVersion).IsRowVersion();
            e.HasIndex(x=>new{x.State,x.SubmittedAtUtc});e.HasIndex(x=>x.ProposerId);
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x=>x.CatalogItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StorageLocation>().WithMany().HasForeignKey(x=>x.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ProposerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ReviewerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StockMovement>().WithMany().HasForeignKey(x=>x.RelatedMovementId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<StockMovement>(e=>{
            e.HasOne<StockMovement>().WithMany().HasForeignKey(x=>x.RelatedMovementId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<InventoryCount>().WithMany().HasForeignKey(x=>x.CountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AdjustmentProposal>().WithMany().HasForeignKey(x=>x.AdjustmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>x.CountId).IsUnique().HasFilter("[CountId] IS NOT NULL").HasDatabaseName("UX_Movement_Count");
            e.HasIndex(x=>x.AdjustmentId).IsUnique().HasFilter("[AdjustmentId] IS NOT NULL").HasDatabaseName("UX_Movement_Adjustment");
        });
        model.Entity<OperationReceipt>().Property(x=>x.ResultKind).HasMaxLength(20).IsRequired().HasDefaultValue("Movement");
        model.Entity<OperationReceipt>().ToTable("OperationReceipts",t=>t.HasCheckConstraint("CK_Operation_ResultKind","[ResultKind] IN ('Movement','Count','Adjustment','Request','Custody','MaintenanceTicket','MaintenanceAsset','Asset')"));
    }
}
