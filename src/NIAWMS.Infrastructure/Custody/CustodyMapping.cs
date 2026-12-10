using Microsoft.EntityFrameworkCore;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Maintenance;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Custody;
internal static class CustodyMapping
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<Checkout>(e=>{
            e.ToTable("Checkouts",t=>{
                t.HasCheckConstraint("CK_Checkout_Condition","[ConditionOut] IN ('Good','Fair')");
                t.HasCheckConstraint("CK_Checkout_Due","[DueAtUtc]>[IssuedAtUtc]");
            });
            e.HasKey(c=>c.Id);e.HasIndex(c=>c.RequestId).IsUnique().HasDatabaseName("UX_Checkout_Request");
            e.HasAlternateKey(c=>new{c.Id,c.AssetId,c.EmployeeId,c.DepartmentIdAtIssue});
            e.Property(c=>c.ConditionOut).HasConversion<string>().HasMaxLength(20);
            e.HasOne<EquipmentRequest>().WithMany().HasForeignKey(c=>c.RequestId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Asset>().WithMany().HasForeignKey(c=>c.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(c=>c.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Department>().WithMany().HasForeignKey(c=>c.DepartmentIdAtIssue).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(c=>c.IssuedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c=>c.DueAtUtc);
        });
        model.Entity<AssetCustody>(e=>{
            e.ToTable("AssetCustodies",t=>t.HasCheckConstraint("CK_Custody_Closed","[ClosedAtUtc] IS NULL OR [ClosedAtUtc]>=[OpenedAtUtc]"));
            e.HasKey(c=>c.Id);e.HasAlternateKey(c=>new{c.Id,c.AssetId});e.Property(c=>c.RowVersion).IsRowVersion();
            e.HasIndex(c=>c.AssetId).IsUnique().HasFilter("[ClosedAtUtc] IS NULL").HasDatabaseName("UX_Custody_OneOpenPerAsset");
            e.HasIndex(c=>c.CheckoutId).IsUnique().HasDatabaseName("UX_Custody_Checkout");
            e.HasIndex(c=>new{c.EmployeeId,c.ClosedAtUtc});e.HasIndex(c=>new{c.DepartmentIdAtIssue,c.ClosedAtUtc});
            e.HasOne<Checkout>().WithMany().HasForeignKey(c=>new{c.CheckoutId,c.AssetId,c.EmployeeId,c.DepartmentIdAtIssue}).HasPrincipalKey(c=>new{c.Id,c.AssetId,c.EmployeeId,c.DepartmentIdAtIssue}).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ReturnRecord>(e=>{
            e.ToTable("ReturnRecords",t=>{
                t.HasCheckConstraint("CK_Return_Physical","[PhysicalReceived]=1");
                t.HasCheckConstraint("CK_Return_Inspection","[Inspection] IN ('Passed','Failed') AND LEN([InspectionNotes])>0 AND [ConditionIn] IN ('Good','Fair','Damaged','MissingComponents')");
                t.HasCheckConstraint("CK_Return_Missing","[ConditionIn]<>'MissingComponents' OR LEN([MissingComponents])>0");
                t.HasCheckConstraint("CK_Return_Consistent","[Inspection]='Failed' OR ([ConditionIn] IN ('Good','Fair') AND LEN([MissingComponents])=0)");
            });
            e.HasKey(r=>r.Id);e.HasAlternateKey(r=>new{r.Id,r.AssetId});e.HasIndex(r=>r.CustodyId).IsUnique().HasDatabaseName("UX_Return_Custody");e.Ignore(r=>r.RequiresFault);
            e.Property(r=>r.ConditionIn).HasConversion<string>().HasMaxLength(20);e.Property(r=>r.Inspection).HasConversion<string>().HasMaxLength(20);
            e.Property(r=>r.MissingComponents).HasMaxLength(500).IsRequired();e.Property(r=>r.InspectionNotes).HasMaxLength(500).IsRequired();
            e.HasOne<AssetCustody>().WithMany().HasForeignKey(r=>new{r.CustodyId,r.AssetId}).HasPrincipalKey(c=>new{c.Id,c.AssetId}).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StorageLocation>().WithMany().HasForeignKey(r=>r.ReceivingLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(r=>r.ReceivedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<MaintenanceTicket>(e=>{
            e.ToTable("MaintenanceTickets",t=>{t.HasCheckConstraint("CK_Ticket_State","[State] IN ('Open','InProgress','Closed')");t.HasCheckConstraint("CK_Ticket_Description","LEN([Description])>0");
                t.HasCheckConstraint("CK_Ticket_Closure","([State]='Closed' AND [ClosedAtUtc] IS NOT NULL AND [ClosedByUserId] IS NOT NULL AND [LastInspection] IS NOT NULL AND [LastInspection]='Passed') OR ([State]<>'Closed' AND [ClosedAtUtc] IS NULL AND [ClosedByUserId] IS NULL)");
                t.HasCheckConstraint("CK_Ticket_Inspection","([LastInspection] IS NULL AND [LastInspectedAtUtc] IS NULL) OR ([LastInspection] IS NOT NULL AND [LastInspection] IN ('Passed','Failed') AND [LastInspectedAtUtc] IS NOT NULL)");
                t.HasCheckConstraint("CK_Ticket_Origin","[SourceReturnId] IS NULL OR [ReportedCustodyId] IS NULL");});
            e.HasOne<AssetCustody>().WithMany().HasForeignKey(t=>new{t.ReportedCustodyId,t.AssetId}).HasPrincipalKey(c=>new{c.Id,c.AssetId}).OnDelete(DeleteBehavior.Restrict);
            e.Property(t=>t.LastInspection).HasConversion<string>().HasMaxLength(20);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(t=>t.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasKey(t=>t.Id);e.Property(t=>t.State).HasConversion<string>().HasMaxLength(20);e.Property(t=>t.Description).HasMaxLength(500).IsRequired();e.Property(t=>t.RowVersion).IsRowVersion();
            e.HasIndex(t=>new{t.AssetId,t.State});e.HasIndex(t=>t.SourceReturnId).IsUnique().HasFilter("[SourceReturnId] IS NOT NULL").HasDatabaseName("UX_Ticket_SourceReturn");
            e.HasOne<Asset>().WithMany().HasForeignKey(t=>t.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(t=>t.ReporterUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ReturnRecord>().WithMany().HasForeignKey(t=>new{t.SourceReturnId,t.AssetId}).HasPrincipalKey(r=>new{r.Id,r.AssetId}).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ServiceAction>(e=>{
            e.ToTable("ServiceActions",t=>t.HasCheckConstraint("CK_ServiceAction_Shape","LEN([Notes])>0 AND ((([TicketId] IS NOT NULL AND [AssetId] IS NULL AND [ObservedCondition] IS NULL) AND (([Kind] IN ('ReturnInspection','Inspection') AND [Inspection] IS NOT NULL AND [Inspection] IN ('Passed','Failed')) OR ([Kind]='FaultClosed' AND [Inspection] IS NOT NULL AND [Inspection]='Passed') OR ([Kind] IN ('FaultReported','Note') AND [Inspection] IS NULL))) OR (([AssetId] IS NOT NULL AND [TicketId] IS NULL) AND (([Kind]='Cleared' AND [Inspection] IS NOT NULL AND [Inspection]='Passed' AND [ObservedCondition] IS NOT NULL AND [ObservedCondition] IN ('Good','Fair')) OR ([Kind] IN ('Unavailable','Lost','Retired') AND [Inspection] IS NULL AND [ObservedCondition] IS NULL))))"));
            e.HasOne<Asset>().WithMany().HasForeignKey(a=>a.AssetId).OnDelete(DeleteBehavior.Restrict);e.HasIndex(a=>new{a.AssetId,a.AtUtc});
            e.Property(a=>a.ObservedCondition).HasConversion<string>().HasMaxLength(20);e.HasKey(a=>a.Id);e.Property(a=>a.Kind).HasConversion<string>().HasMaxLength(30);e.Property(a=>a.Inspection).HasConversion<string>().HasMaxLength(20);e.Property(a=>a.Notes).HasMaxLength(500).IsRequired();
            e.HasIndex(a=>new{a.TicketId,a.AtUtc});e.HasOne<MaintenanceTicket>().WithMany().HasForeignKey(a=>a.TicketId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(a=>a.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
