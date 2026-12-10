using Microsoft.EntityFrameworkCore;
using NIAWMS.Domain.Import;
using NIAWMS.Domain.Inventory;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Import;
internal static class ImportMapping
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<ImportBatch>(e=>{
            e.ToTable("ImportBatches",t=>{
                t.HasCheckConstraint("CK_ImportBatch_Type","[RecordType] IN ('Assets','OpeningStock')");
                t.HasCheckConstraint("CK_ImportBatch_Hashes","LEN([FileHash])=64 AND [FileHash] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%' AND LEN([Digest])=64 AND [Digest] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%'");
                t.HasCheckConstraint("CK_ImportBatch_State","[TotalRows] BETWEEN 1 AND 1000 AND (([CompletedUtc] IS NULL AND [CompletedBy] IS NULL AND [AcceptedRows]=0 AND [ReplayedRows]=0) OR ([CompletedUtc] IS NOT NULL AND [CompletedBy] IS NOT NULL AND [CompletedUtc]>=[CreatedUtc] AND [AcceptedRows]>=0 AND [ReplayedRows]>=0 AND [AcceptedRows]+[ReplayedRows]=[TotalRows]))");
            });
            e.HasKey(b=>b.Id);e.Property(b=>b.SourceSystem).HasMaxLength(64).IsRequired();e.Property(b=>b.RecordType).HasConversion<string>().HasMaxLength(20);
            e.Property(b=>b.FileHash).HasMaxLength(64).IsRequired();e.Property(b=>b.Digest).HasMaxLength(64).IsRequired();e.Property(b=>b.RowVersion).IsRowVersion();
            e.HasIndex(b=>new{b.SourceSystem,b.RecordType,b.Digest}).IsUnique().HasDatabaseName("UX_ImportBatch_Source_Type_Digest");
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(b=>b.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(b=>b.CompletedBy).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ImportRow>(e=>{
            e.ToTable("ImportRows",t=>{
                t.HasCheckConstraint("CK_ImportRow_Hash","LEN([RowHash])=64 AND [RowHash] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%'");
                t.HasCheckConstraint("CK_ImportRow_Result","([RecordType]='Assets' AND [ResultKind]='Asset' AND [ResultBalance] IS NULL) OR ([RecordType]='OpeningStock' AND [ResultKind]='Movement' AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)");
            });
            e.HasKey(r=>r.Id);e.Property(r=>r.SourceSystem).HasMaxLength(64).IsRequired();e.Property(r=>r.SourceKey).HasMaxLength(64).IsRequired();
            e.Property(r=>r.RecordType).HasConversion<string>().HasMaxLength(20);e.Property(r=>r.RowHash).HasMaxLength(64).IsRequired();
            e.Property(r=>r.ResultKind).HasMaxLength(20).IsRequired();e.Property(r=>r.ResultBalance).HasPrecision(18,3);
            e.HasIndex(r=>new{r.SourceSystem,r.RecordType,r.SourceKey}).IsUnique().HasDatabaseName("UX_ImportRow_Source_Type_Key");
            e.HasIndex(r=>r.OperationReceiptId).IsUnique();
            e.HasOne<ImportBatch>().WithMany().HasForeignKey(r=>r.BatchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OperationReceipt>().WithMany().HasForeignKey(r=>r.OperationReceiptId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Domain.Organization.AuditEvent>().HasIndex(a=>new{a.AtUtc,a.Id});
        model.Entity<Domain.EquipmentOperations.Checkout>().HasIndex(c=>new{c.DueAtUtc,c.Id});
    }
}
