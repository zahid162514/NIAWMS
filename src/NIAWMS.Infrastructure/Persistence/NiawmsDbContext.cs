using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Infrastructure.Persistence;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; } = true;
    public int AuthorizationVersion { get; set; } = 1;
}

public sealed class NiawmsDbContext(DbContextOptions<NiawmsDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<NIAWMS.Domain.Catalog.Category> Categories => Set<NIAWMS.Domain.Catalog.Category>();
    public DbSet<NIAWMS.Domain.Catalog.CatalogItem> CatalogItems => Set<NIAWMS.Domain.Catalog.CatalogItem>();
    public DbSet<NIAWMS.Domain.Catalog.Warehouse> Warehouses => Set<NIAWMS.Domain.Catalog.Warehouse>();
    public DbSet<NIAWMS.Domain.Catalog.StorageLocation> StorageLocations => Set<NIAWMS.Domain.Catalog.StorageLocation>();
    public DbSet<NIAWMS.Domain.Catalog.Asset> Assets => Set<NIAWMS.Domain.Catalog.Asset>();
    public DbSet<NIAWMS.Domain.Inventory.StockBalance> StockBalances => Set<NIAWMS.Domain.Inventory.StockBalance>();
    public DbSet<NIAWMS.Domain.Inventory.StockMovement> StockMovements => Set<NIAWMS.Domain.Inventory.StockMovement>();
    public DbSet<NIAWMS.Domain.Inventory.StockMovementLine> StockMovementLines => Set<NIAWMS.Domain.Inventory.StockMovementLine>();
    public DbSet<NIAWMS.Domain.Inventory.OperationReceipt> OperationReceipts => Set<NIAWMS.Domain.Inventory.OperationReceipt>();
    public DbSet<NIAWMS.Domain.Inventory.InventoryCount> InventoryCounts => Set<NIAWMS.Domain.Inventory.InventoryCount>();
    public DbSet<NIAWMS.Domain.Inventory.AdjustmentProposal> AdjustmentProposals => Set<NIAWMS.Domain.Inventory.AdjustmentProposal>();

    public DbSet<NIAWMS.Domain.EquipmentOperations.EquipmentRequest> EquipmentRequests => Set<NIAWMS.Domain.EquipmentOperations.EquipmentRequest>();
    public DbSet<NIAWMS.Domain.EquipmentOperations.ApprovalDecision> ApprovalDecisions => Set<NIAWMS.Domain.EquipmentOperations.ApprovalDecision>();

    public DbSet<NIAWMS.Domain.EquipmentOperations.Checkout> Checkouts => Set<NIAWMS.Domain.EquipmentOperations.Checkout>();
    public DbSet<NIAWMS.Domain.EquipmentOperations.AssetCustody> AssetCustodies => Set<NIAWMS.Domain.EquipmentOperations.AssetCustody>();
    public DbSet<NIAWMS.Domain.EquipmentOperations.ReturnRecord> ReturnRecords => Set<NIAWMS.Domain.EquipmentOperations.ReturnRecord>();
    public DbSet<NIAWMS.Domain.Maintenance.MaintenanceTicket> MaintenanceTickets => Set<NIAWMS.Domain.Maintenance.MaintenanceTicket>();
    public DbSet<NIAWMS.Domain.Maintenance.ServiceAction> ServiceActions => Set<NIAWMS.Domain.Maintenance.ServiceAction>();
    public DbSet<NIAWMS.Domain.Import.ImportBatch> ImportBatches => Set<NIAWMS.Domain.Import.ImportBatch>();
    public DbSet<NIAWMS.Domain.Import.ImportRow> ImportRows => Set<NIAWMS.Domain.Import.ImportRow>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        NIAWMS.Infrastructure.Import.ImportMapping.Configure(builder);
        NIAWMS.Infrastructure.Catalog.CatalogMapping.Configure(builder);
        NIAWMS.Infrastructure.Inventory.StockMapping.Configure(builder);
        NIAWMS.Infrastructure.Inventory.StockReviewMapping.Configure(builder);
        NIAWMS.Infrastructure.Requests.RequestMapping.Configure(builder);
        NIAWMS.Infrastructure.Custody.CustodyMapping.Configure(builder);
        builder.Entity<Department>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        builder.Entity<Employee>(e =>
        {
            e.Property(x => x.EmployeeCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
            e.HasIndex(x => x.EmployeeCode).IsUnique();
            e.HasIndex(x => x.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuditEvent>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(80).IsRequired();
            e.Property(x => x.Outcome).HasMaxLength(30).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.CorrelationId).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.EntityType, x.EntityId, x.AtUtc });
            e.HasIndex(x => new { x.ActorId, x.AtUtc });
        });
    }

    private void RequireAppendOnly()
    {
        if(ChangeTracker.Entries<NIAWMS.Domain.Import.ImportRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted))throw new RuleException("ImportProvenanceIsImmutable");
        foreach(var entry in ChangeTracker.Entries<NIAWMS.Domain.Import.ImportBatch>())
        {
            if(entry.State==EntityState.Deleted||entry.State==EntityState.Modified&&(entry.Property(b=>b.CompletedUtc).OriginalValue is not null||entry.Properties.Any(p=>p.IsModified&&p.Metadata.Name is not ("CompletedUtc" or "CompletedBy" or "AcceptedRows" or "ReplayedRows" or "RowVersion"))))throw new RuleException("ImportProvenanceIsImmutable");
        }
        if(ChangeTracker.Entries().Any(e=>e.Entity is NIAWMS.Domain.EquipmentOperations.Checkout or NIAWMS.Domain.EquipmentOperations.ReturnRecord or NIAWMS.Domain.Maintenance.ServiceAction
            && e.State is EntityState.Modified or EntityState.Deleted))throw new RuleException("CustodyHistoryIsImmutable");
        foreach(var entry in ChangeTracker.Entries<NIAWMS.Domain.EquipmentOperations.AssetCustody>())
        {
            if(entry.State==EntityState.Deleted)throw new RuleException("CustodyHistoryIsImmutable");
            if(entry.State!=EntityState.Modified)continue;
            if(entry.Property(c=>c.ClosedAtUtc).OriginalValue is not null||entry.Properties.Any(p=>p.IsModified&&p.Metadata.Name is not ("ClosedAtUtc" or "RowVersion")))
                throw new RuleException("CustodyHistoryIsImmutable");
        }
        foreach(var entry in ChangeTracker.Entries<NIAWMS.Domain.Maintenance.MaintenanceTicket>())
        {
            if(entry.State==EntityState.Deleted)throw new RuleException("FaultHistoryIsImmutable");
            if(entry.State==EntityState.Modified&&entry.Property(t=>t.State).OriginalValue==NIAWMS.Domain.Maintenance.TicketState.Closed)throw new RuleException("FaultHistoryIsImmutable");
            if(entry.State==EntityState.Modified&&entry.Properties.Any(p=>p.IsModified&&p.Metadata.Name is "AssetId" or "ReporterUserId" or "Description" or "ReportedAtUtc" or "SourceReturnId" or "ReportedCustodyId"))
                throw new RuleException("FaultHistoryIsImmutable");
        }
        foreach(var entry in ChangeTracker.Entries<NIAWMS.Domain.EquipmentOperations.EquipmentRequest>())
        {
            if(entry.State==EntityState.Deleted)throw new RuleException("RequestHistoryIsImmutable");
            if(entry.State!=EntityState.Modified)continue;
            string[] lifecycle=["IssuedAtUtc","ReturnedAtUtc","ClosedAtUtc"];
            if(entry.Properties.Any(p=>p.IsModified&&lifecycle.Contains(p.Metadata.Name)&&p.OriginalValue is not null))throw new RuleException("RequestHistoryIsImmutable");
            string[] always=["RequesterEmployeeId","CreatedAtUtc"];
            string[] submitted=["DepartmentIdAtSubmission","AssetId","Purpose","RequiredFromUtc","ExpectedReturnUtc","SubmittedAtUtc"];
            if(entry.Properties.Any(p=>p.IsModified&&(always.Contains(p.Metadata.Name)||(entry.Property(x=>x.SubmittedAtUtc).OriginalValue is not null&&submitted.Contains(p.Metadata.Name)))))
                throw new RuleException("SubmittedFactsAreImmutable");
            if(entry.Property(x=>x.DecidedAtUtc).OriginalValue is not null&&entry.Property(x=>x.DecidedAtUtc).IsModified)
                throw new RuleException("DecisionIsImmutable");
            if(entry.Property(x=>x.State).OriginalValue is NIAWMS.Domain.EquipmentOperations.RequestState.Rejected or NIAWMS.Domain.EquipmentOperations.RequestState.Cancelled or NIAWMS.Domain.EquipmentOperations.RequestState.Closed)
                throw new RuleException("RequestHistoryIsImmutable");
        }
        if(ChangeTracker.Entries<NIAWMS.Domain.EquipmentOperations.ApprovalDecision>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted))
            throw new RuleException("DecisionIsImmutable");
        foreach(var entry in ChangeTracker.Entries<NIAWMS.Domain.Inventory.InventoryCount>())
        {
            if(entry.State==EntityState.Deleted)throw new RuleException("ReviewHistoryIsImmutable");
            if(entry.State!=EntityState.Modified)continue;
            var state=entry.Property(x=>x.State).OriginalValue;
            if(state is NIAWMS.Domain.Inventory.ReviewState.Posted or NIAWMS.Domain.Inventory.ReviewState.Rejected or NIAWMS.Domain.Inventory.ReviewState.Cancelled)
                throw new RuleException("ReviewHistoryIsImmutable");
            string[] frozen=["CatalogItemId","StorageLocationId","UnitCode","SnapshotQuantity","SnapshotRowVersion","CounterId","OpenedAtUtc"];
            if(entry.Properties.Any(p=>p.IsModified&&(frozen.Contains(p.Metadata.Name)||(state!=NIAWMS.Domain.Inventory.ReviewState.Draft&&p.Metadata.Name is "CountedQuantity" or "Reason" or "SubmittedAtUtc"))))
                throw new RuleException("SubmittedFactsAreImmutable");
        }
        foreach(var entry in ChangeTracker.Entries<NIAWMS.Domain.Inventory.AdjustmentProposal>())
        {
            if(entry.State==EntityState.Deleted)throw new RuleException("ReviewHistoryIsImmutable");
            if(entry.State!=EntityState.Modified)continue;
            if(entry.Property(x=>x.State).OriginalValue!=NIAWMS.Domain.Inventory.ReviewState.Submitted)throw new RuleException("ReviewHistoryIsImmutable");
            string[] frozen=["CatalogItemId","StorageLocationId","UnitCode","Delta","Reason","ProposerId","SubmittedAtUtc","RelatedMovementId"];
            if(entry.Properties.Any(p=>p.IsModified&&frozen.Contains(p.Metadata.Name)))throw new RuleException("SubmittedFactsAreImmutable");
        }
        if (ChangeTracker.Entries<AuditEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new RuleException("AuditIsAppendOnly");
        if(ChangeTracker.Entries().Any(x=>(x.Entity is NIAWMS.Domain.Inventory.StockMovement or NIAWMS.Domain.Inventory.StockMovementLine)
            && (x.State is EntityState.Modified or EntityState.Deleted)))throw new RuleException("LedgerIsAppendOnly");
        if(ChangeTracker.Entries<NIAWMS.Domain.Inventory.OperationReceipt>().Any(x=>x.State==EntityState.Deleted
            || (x.State==EntityState.Modified&&x.Property(r=>r.CompletedAtUtc).OriginalValue is not null)))
            throw new RuleException("OperationReceiptIsImmutable");
    }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken cancellationToken=default)
    {
        RequireAppendOnly();return base.SaveChangesAsync(acceptAllChangesOnSuccess,cancellationToken);
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {RequireAppendOnly();return base.SaveChanges(acceptAllChangesOnSuccess);}
}
