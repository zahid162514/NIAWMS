using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NIAWMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EquipmentRequestsAndDecisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts");

            migrationBuilder.CreateTable(
                name: "EquipmentRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequesterEmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentIdAtSubmission = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequiredFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpectedReturnUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    State = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentRequests", x => x.Id);
                    table.UniqueConstraint("AK_EquipmentRequests_Id_RequesterEmployeeId", x => new { x.Id, x.RequesterEmployeeId });
                    table.CheckConstraint("CK_Request_Dates", "[ExpectedReturnUtc]>[RequiredFromUtc]");
                    table.CheckConstraint("CK_Request_Purpose", "LEN([Purpose])>0");
                    table.CheckConstraint("CK_Request_State", "([State] IN ('Draft','Submitted') AND [DecidedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL) OR ([State] IN ('Approved','Rejected') AND [DecidedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL) OR ([State]='Cancelled' AND [CancelledAtUtc] IS NOT NULL AND LEN([CancellationReason])>0)");
                    table.CheckConstraint("CK_Request_Submission", "([SubmittedAtUtc] IS NULL AND [DepartmentIdAtSubmission] IS NULL AND [State] IN ('Draft','Cancelled')) OR ([SubmittedAtUtc] IS NOT NULL AND [DepartmentIdAtSubmission] IS NOT NULL AND [State]<>'Draft')");
                    table.ForeignKey(
                        name: "FK_EquipmentRequests_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentRequests_Departments_DepartmentIdAtSubmission",
                        column: x => x.DepartmentIdAtSubmission,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentRequests_Employees_RequesterEmployeeId",
                        column: x => x.RequesterEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequesterEmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewerEmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Approved = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalDecisions", x => x.Id);
                    table.CheckConstraint("CK_RequestDecision_Independent", "[ReviewerEmployeeId]<>[RequesterEmployeeId]");
                    table.CheckConstraint("CK_RequestDecision_Reason", "[Approved]=1 OR LEN([Reason])>0");
                    table.ForeignKey(
                        name: "FK_ApprovalDecisions_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalDecisions_Employees_ReviewerEmployeeId",
                        column: x => x.ReviewerEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalDecisions_EquipmentRequests_RequestId_RequesterEmployeeId",
                        columns: x => new { x.RequestId, x.RequesterEmployeeId },
                        principalTable: "EquipmentRequests",
                        principalColumns: new[] { "Id", "RequesterEmployeeId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts",
                sql: "([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND (([ResultKind]='Request' AND [ResultBalance] IS NULL) OR ([ResultKind]<>'Request' AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment','Request')");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalDecisions_ActorUserId",
                table: "ApprovalDecisions",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalDecisions_RequestId_RequesterEmployeeId",
                table: "ApprovalDecisions",
                columns: new[] { "RequestId", "RequesterEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalDecisions_ReviewerEmployeeId",
                table: "ApprovalDecisions",
                column: "ReviewerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "UX_RequestDecision_Request",
                table: "ApprovalDecisions",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentRequests_AssetId",
                table: "EquipmentRequests",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentRequests_DepartmentIdAtSubmission_State_CreatedAtUtc",
                table: "EquipmentRequests",
                columns: new[] { "DepartmentIdAtSubmission", "State", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentRequests_RequesterEmployeeId_CreatedAtUtc",
                table: "EquipmentRequests",
                columns: new[] { "RequesterEmployeeId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApprovalDecisions");

            migrationBuilder.DropTable(
                name: "EquipmentRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts",
                sql: "([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment')");
        }
    }
}
