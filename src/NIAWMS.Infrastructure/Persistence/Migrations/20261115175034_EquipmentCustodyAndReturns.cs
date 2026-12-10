using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NIAWMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EquipmentCustodyAndReturns : Migration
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

            migrationBuilder.DropCheckConstraint(
                name: "CK_Request_State",
                table: "EquipmentRequests");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClosedAtUtc",
                table: "EquipmentRequests",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "IssuedAtUtc",
                table: "EquipmentRequests",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReturnedAtUtc",
                table: "EquipmentRequests",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Checkouts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentIdAtIssue = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IssuedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ConditionOut = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Checkouts", x => x.Id);
                    table.UniqueConstraint("AK_Checkouts_Id_AssetId_EmployeeId_DepartmentIdAtIssue", x => new { x.Id, x.AssetId, x.EmployeeId, x.DepartmentIdAtIssue });
                    table.CheckConstraint("CK_Checkout_Condition", "[ConditionOut] IN ('Good','Fair')");
                    table.CheckConstraint("CK_Checkout_Due", "[DueAtUtc]>[IssuedAtUtc]");
                    table.ForeignKey(
                        name: "FK_Checkouts_AspNetUsers_IssuedByUserId",
                        column: x => x.IssuedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Checkouts_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Checkouts_Departments_DepartmentIdAtIssue",
                        column: x => x.DepartmentIdAtIssue,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Checkouts_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Checkouts_EquipmentRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "EquipmentRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AssetCustodies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckoutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentIdAtIssue = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetCustodies", x => x.Id);
                    table.UniqueConstraint("AK_AssetCustodies_Id_AssetId", x => new { x.Id, x.AssetId });
                    table.CheckConstraint("CK_Custody_Closed", "[ClosedAtUtc] IS NULL OR [ClosedAtUtc]>=[OpenedAtUtc]");
                    table.ForeignKey(
                        name: "FK_AssetCustodies_Checkouts_CheckoutId_AssetId_EmployeeId_DepartmentIdAtIssue",
                        columns: x => new { x.CheckoutId, x.AssetId, x.EmployeeId, x.DepartmentIdAtIssue },
                        principalTable: "Checkouts",
                        principalColumns: new[] { "Id", "AssetId", "EmployeeId", "DepartmentIdAtIssue" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustodyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceivingLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceivedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ConditionIn = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MissingComponents = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Inspection = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    InspectionNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PhysicalReceived = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnRecords", x => x.Id);
                    table.UniqueConstraint("AK_ReturnRecords_Id_AssetId", x => new { x.Id, x.AssetId });
                    table.CheckConstraint("CK_Return_Consistent", "[Inspection]='Failed' OR ([ConditionIn] IN ('Good','Fair') AND LEN([MissingComponents])=0)");
                    table.CheckConstraint("CK_Return_Inspection", "[Inspection] IN ('Passed','Failed') AND LEN([InspectionNotes])>0 AND [ConditionIn] IN ('Good','Fair','Damaged','MissingComponents')");
                    table.CheckConstraint("CK_Return_Missing", "[ConditionIn]<>'MissingComponents' OR LEN([MissingComponents])>0");
                    table.CheckConstraint("CK_Return_Physical", "[PhysicalReceived]=1");
                    table.ForeignKey(
                        name: "FK_ReturnRecords_AspNetUsers_ReceivedByUserId",
                        column: x => x.ReceivedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnRecords_AssetCustodies_CustodyId_AssetId",
                        columns: x => new { x.CustodyId, x.AssetId },
                        principalTable: "AssetCustodies",
                        principalColumns: new[] { "Id", "AssetId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnRecords_StorageLocations_ReceivingLocationId",
                        column: x => x.ReceivingLocationId,
                        principalTable: "StorageLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceTickets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReporterUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    State = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SourceReturnId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReportedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceTickets", x => x.Id);
                    table.CheckConstraint("CK_Ticket_Description", "LEN([Description])>0");
                    table.CheckConstraint("CK_Ticket_State", "[State] IN ('Open','InProgress','Closed')");
                    table.ForeignKey(
                        name: "FK_MaintenanceTickets_AspNetUsers_ReporterUserId",
                        column: x => x.ReporterUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceTickets_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceTickets_ReturnRecords_SourceReturnId_AssetId",
                        columns: x => new { x.SourceReturnId, x.AssetId },
                        principalTable: "ReturnRecords",
                        principalColumns: new[] { "Id", "AssetId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiceActions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Inspection = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceActions", x => x.Id);
                    table.CheckConstraint("CK_ServiceAction_ReturnInspection", "[Kind]='ReturnInspection' AND [Inspection] IN ('Passed','Failed') AND LEN([Notes])>0");
                    table.ForeignKey(
                        name: "FK_ServiceActions_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServiceActions_MaintenanceTickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "MaintenanceTickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts",
                sql: "([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND (([ResultKind] IN ('Request','Custody') AND [ResultBalance] IS NULL) OR ([ResultKind] NOT IN ('Request','Custody') AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment','Request','Custody')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Request_LifecycleDates",
                table: "EquipmentRequests",
                sql: "([IssuedAtUtc] IS NULL OR ([IssuedAtUtc]>=[RequiredFromUtc] AND [IssuedAtUtc]<[ExpectedReturnUtc])) AND ([ReturnedAtUtc] IS NULL OR [ReturnedAtUtc]>=[IssuedAtUtc]) AND ([ClosedAtUtc] IS NULL OR [ClosedAtUtc]>=[ReturnedAtUtc])");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Request_State",
                table: "EquipmentRequests",
                sql: "([State] IN ('Draft','Submitted') AND [DecidedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL AND [IssuedAtUtc] IS NULL AND [ReturnedAtUtc] IS NULL AND [ClosedAtUtc] IS NULL) OR ([State] IN ('Approved','Rejected') AND [DecidedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL AND [IssuedAtUtc] IS NULL AND [ReturnedAtUtc] IS NULL AND [ClosedAtUtc] IS NULL) OR ([State]='Cancelled' AND [CancelledAtUtc] IS NOT NULL AND LEN([CancellationReason])>0 AND [IssuedAtUtc] IS NULL AND [ReturnedAtUtc] IS NULL AND [ClosedAtUtc] IS NULL) OR ([State]='Issued' AND [DecidedAtUtc] IS NOT NULL AND [IssuedAtUtc] IS NOT NULL AND [ReturnedAtUtc] IS NULL AND [ClosedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL) OR ([State]='Returned' AND [DecidedAtUtc] IS NOT NULL AND [IssuedAtUtc] IS NOT NULL AND [ReturnedAtUtc] IS NOT NULL AND [ClosedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL) OR ([State]='Closed' AND [DecidedAtUtc] IS NOT NULL AND [IssuedAtUtc] IS NOT NULL AND [ReturnedAtUtc] IS NOT NULL AND [ClosedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_AssetCustodies_CheckoutId_AssetId_EmployeeId_DepartmentIdAtIssue",
                table: "AssetCustodies",
                columns: new[] { "CheckoutId", "AssetId", "EmployeeId", "DepartmentIdAtIssue" });

            migrationBuilder.CreateIndex(
                name: "IX_AssetCustodies_DepartmentIdAtIssue_ClosedAtUtc",
                table: "AssetCustodies",
                columns: new[] { "DepartmentIdAtIssue", "ClosedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AssetCustodies_EmployeeId_ClosedAtUtc",
                table: "AssetCustodies",
                columns: new[] { "EmployeeId", "ClosedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_Custody_Checkout",
                table: "AssetCustodies",
                column: "CheckoutId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Custody_OneOpenPerAsset",
                table: "AssetCustodies",
                column: "AssetId",
                unique: true,
                filter: "[ClosedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Checkouts_AssetId",
                table: "Checkouts",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Checkouts_DepartmentIdAtIssue",
                table: "Checkouts",
                column: "DepartmentIdAtIssue");

            migrationBuilder.CreateIndex(
                name: "IX_Checkouts_DueAtUtc",
                table: "Checkouts",
                column: "DueAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Checkouts_EmployeeId",
                table: "Checkouts",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_Checkouts_IssuedByUserId",
                table: "Checkouts",
                column: "IssuedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Checkout_Request",
                table: "Checkouts",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceTickets_AssetId_State",
                table: "MaintenanceTickets",
                columns: new[] { "AssetId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceTickets_ReporterUserId",
                table: "MaintenanceTickets",
                column: "ReporterUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceTickets_SourceReturnId_AssetId",
                table: "MaintenanceTickets",
                columns: new[] { "SourceReturnId", "AssetId" });

            migrationBuilder.CreateIndex(
                name: "UX_Ticket_SourceReturn",
                table: "MaintenanceTickets",
                column: "SourceReturnId",
                unique: true,
                filter: "[SourceReturnId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnRecords_CustodyId_AssetId",
                table: "ReturnRecords",
                columns: new[] { "CustodyId", "AssetId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnRecords_ReceivedByUserId",
                table: "ReturnRecords",
                column: "ReceivedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnRecords_ReceivingLocationId",
                table: "ReturnRecords",
                column: "ReceivingLocationId");

            migrationBuilder.CreateIndex(
                name: "UX_Return_Custody",
                table: "ReturnRecords",
                column: "CustodyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceActions_ActorUserId",
                table: "ServiceActions",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceActions_TicketId_AtUtc",
                table: "ServiceActions",
                columns: new[] { "TicketId", "AtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceActions");

            migrationBuilder.DropTable(
                name: "MaintenanceTickets");

            migrationBuilder.DropTable(
                name: "ReturnRecords");

            migrationBuilder.DropTable(
                name: "AssetCustodies");

            migrationBuilder.DropTable(
                name: "Checkouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Request_LifecycleDates",
                table: "EquipmentRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Request_State",
                table: "EquipmentRequests");

            migrationBuilder.DropColumn(
                name: "ClosedAtUtc",
                table: "EquipmentRequests");

            migrationBuilder.DropColumn(
                name: "IssuedAtUtc",
                table: "EquipmentRequests");

            migrationBuilder.DropColumn(
                name: "ReturnedAtUtc",
                table: "EquipmentRequests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts",
                sql: "([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND (([ResultKind]='Request' AND [ResultBalance] IS NULL) OR ([ResultKind]<>'Request' AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment','Request')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Request_State",
                table: "EquipmentRequests",
                sql: "([State] IN ('Draft','Submitted') AND [DecidedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL) OR ([State] IN ('Approved','Rejected') AND [DecidedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL) OR ([State]='Cancelled' AND [CancelledAtUtc] IS NOT NULL AND LEN([CancellationReason])>0)");
        }
    }
}
