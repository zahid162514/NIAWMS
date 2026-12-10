using Microsoft.EntityFrameworkCore;
using NIAWMS.Domain.Catalog;
using NIAWMS.Domain.EquipmentOperations;
using NIAWMS.Domain.Organization;
using NIAWMS.Infrastructure.Persistence;
namespace NIAWMS.Infrastructure.Requests;
internal static class RequestMapping
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<EquipmentRequest>(e=>{
            e.ToTable("EquipmentRequests",t=>{
                t.HasCheckConstraint("CK_Request_LifecycleDates","([IssuedAtUtc] IS NULL OR ([IssuedAtUtc]>=[RequiredFromUtc] AND [IssuedAtUtc]<[ExpectedReturnUtc])) AND ([ReturnedAtUtc] IS NULL OR [ReturnedAtUtc]>=[IssuedAtUtc]) AND ([ClosedAtUtc] IS NULL OR [ClosedAtUtc]>=[ReturnedAtUtc])");
                t.HasCheckConstraint("CK_Request_Dates","[ExpectedReturnUtc]>[RequiredFromUtc]");
                t.HasCheckConstraint("CK_Request_Purpose","LEN([Purpose])>0");
                t.HasCheckConstraint("CK_Request_Submission","([SubmittedAtUtc] IS NULL AND [DepartmentIdAtSubmission] IS NULL AND [State] IN ('Draft','Cancelled')) OR ([SubmittedAtUtc] IS NOT NULL AND [DepartmentIdAtSubmission] IS NOT NULL AND [State]<>'Draft')");
                t.HasCheckConstraint("CK_Request_State","([State] IN ('Draft','Submitted') AND [DecidedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL AND [IssuedAtUtc] IS NULL AND [ReturnedAtUtc] IS NULL AND [ClosedAtUtc] IS NULL) OR ([State] IN ('Approved','Rejected') AND [DecidedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL AND [IssuedAtUtc] IS NULL AND [ReturnedAtUtc] IS NULL AND [ClosedAtUtc] IS NULL) OR ([State]='Cancelled' AND [CancelledAtUtc] IS NOT NULL AND LEN([CancellationReason])>0 AND [IssuedAtUtc] IS NULL AND [ReturnedAtUtc] IS NULL AND [ClosedAtUtc] IS NULL) OR ([State]='Issued' AND [DecidedAtUtc] IS NOT NULL AND [IssuedAtUtc] IS NOT NULL AND [ReturnedAtUtc] IS NULL AND [ClosedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL) OR ([State]='Returned' AND [DecidedAtUtc] IS NOT NULL AND [IssuedAtUtc] IS NOT NULL AND [ReturnedAtUtc] IS NOT NULL AND [ClosedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL) OR ([State]='Closed' AND [DecidedAtUtc] IS NOT NULL AND [IssuedAtUtc] IS NOT NULL AND [ReturnedAtUtc] IS NOT NULL AND [ClosedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL)");
            });
            e.HasKey(x=>x.Id);e.HasAlternateKey(x=>new{x.Id,x.RequesterEmployeeId});
            e.Property(x=>x.Purpose).HasMaxLength(500).IsRequired();e.Property(x=>x.CancellationReason).HasMaxLength(500).IsRequired();
            e.Property(x=>x.State).HasConversion<string>().HasMaxLength(20);e.Property(x=>x.RowVersion).IsRowVersion();
            e.HasIndex(x=>new{x.DepartmentIdAtSubmission,x.State,x.CreatedAtUtc});e.HasIndex(x=>new{x.RequesterEmployeeId,x.CreatedAtUtc});
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.RequesterEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Department>().WithMany().HasForeignKey(x=>x.DepartmentIdAtSubmission).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Asset>().WithMany().HasForeignKey(x=>x.AssetId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ApprovalDecision>(e=>{
            e.ToTable("ApprovalDecisions",t=>{
                t.HasCheckConstraint("CK_RequestDecision_Independent","[ReviewerEmployeeId]<>[RequesterEmployeeId]");
                t.HasCheckConstraint("CK_RequestDecision_Reason","[Approved]=1 OR LEN([Reason])>0");
            });
            e.HasKey(x=>x.Id);e.HasIndex(x=>x.RequestId).IsUnique().HasDatabaseName("UX_RequestDecision_Request");
            e.Property(x=>x.Reason).HasMaxLength(500).IsRequired();
            e.HasOne<EquipmentRequest>().WithMany().HasForeignKey(x=>new{x.RequestId,x.RequesterEmployeeId}).HasPrincipalKey(x=>new{x.Id,x.RequesterEmployeeId}).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.ReviewerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
