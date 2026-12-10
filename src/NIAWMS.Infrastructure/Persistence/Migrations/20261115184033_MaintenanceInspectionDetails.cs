using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NIAWMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MaintenanceInspectionDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceAction_ReturnInspection",
                table: "ServiceActions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts");

            migrationBuilder.AlterColumn<Guid>(
                name: "TicketId",
                table: "ServiceActions",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<string>(
                name: "Inspection",
                table: "ServiceActions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<Guid>(
                name: "AssetId",
                table: "ServiceActions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ObservedCondition",
                table: "ServiceActions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClosedAtUtc",
                table: "MaintenanceTickets",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClosedByUserId",
                table: "MaintenanceTickets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastInspectedAtUtc",
                table: "MaintenanceTickets",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastInspection",
                table: "MaintenanceTickets",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReportedCustodyId",
                table: "MaintenanceTickets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAtUtc",
                table: "MaintenanceTickets",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceActions_AssetId_AtUtc",
                table: "ServiceActions",
                columns: new[] { "AssetId", "AtUtc" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceAction_Shape",
                table: "ServiceActions",
                sql: "LEN([Notes])>0 AND ((([TicketId] IS NOT NULL AND [AssetId] IS NULL AND [ObservedCondition] IS NULL) AND (([Kind] IN ('ReturnInspection','Inspection') AND [Inspection] IS NOT NULL AND [Inspection] IN ('Passed','Failed')) OR ([Kind]='FaultClosed' AND [Inspection] IS NOT NULL AND [Inspection]='Passed') OR ([Kind] IN ('FaultReported','Note') AND [Inspection] IS NULL))) OR (([AssetId] IS NOT NULL AND [TicketId] IS NULL) AND (([Kind]='Cleared' AND [Inspection] IS NOT NULL AND [Inspection]='Passed' AND [ObservedCondition] IS NOT NULL AND [ObservedCondition] IN ('Good','Fair')) OR ([Kind] IN ('Unavailable','Lost','Retired') AND [Inspection] IS NULL AND [ObservedCondition] IS NULL))))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts",
                sql: "([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND (([ResultKind] IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset') AND [ResultBalance] IS NULL) OR ([ResultKind] NOT IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset') AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment','Request','Custody','MaintenanceTicket','MaintenanceAsset')");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceTickets_ClosedByUserId",
                table: "MaintenanceTickets",
                column: "ClosedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceTickets_ReportedCustodyId_AssetId",
                table: "MaintenanceTickets",
                columns: new[] { "ReportedCustodyId", "AssetId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ticket_Closure",
                table: "MaintenanceTickets",
                sql: "([State]='Closed' AND [ClosedAtUtc] IS NOT NULL AND [ClosedByUserId] IS NOT NULL AND [LastInspection] IS NOT NULL AND [LastInspection]='Passed') OR ([State]<>'Closed' AND [ClosedAtUtc] IS NULL AND [ClosedByUserId] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ticket_Inspection",
                table: "MaintenanceTickets",
                sql: "([LastInspection] IS NULL AND [LastInspectedAtUtc] IS NULL) OR ([LastInspection] IS NOT NULL AND [LastInspection] IN ('Passed','Failed') AND [LastInspectedAtUtc] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ticket_Origin",
                table: "MaintenanceTickets",
                sql: "[SourceReturnId] IS NULL OR [ReportedCustodyId] IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_MaintenanceTickets_AspNetUsers_ClosedByUserId",
                table: "MaintenanceTickets",
                column: "ClosedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MaintenanceTickets_AssetCustodies_ReportedCustodyId_AssetId",
                table: "MaintenanceTickets",
                columns: new[] { "ReportedCustodyId", "AssetId" },
                principalTable: "AssetCustodies",
                principalColumns: new[] { "Id", "AssetId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceActions_Assets_AssetId",
                table: "ServiceActions",
                column: "AssetId",
                principalTable: "Assets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MaintenanceTickets_AspNetUsers_ClosedByUserId",
                table: "MaintenanceTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_MaintenanceTickets_AssetCustodies_ReportedCustodyId_AssetId",
                table: "MaintenanceTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceActions_Assets_AssetId",
                table: "ServiceActions");

            migrationBuilder.DropIndex(
                name: "IX_ServiceActions_AssetId_AtUtc",
                table: "ServiceActions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceAction_Shape",
                table: "ServiceActions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts");

            migrationBuilder.DropIndex(
                name: "IX_MaintenanceTickets_ClosedByUserId",
                table: "MaintenanceTickets");

            migrationBuilder.DropIndex(
                name: "IX_MaintenanceTickets_ReportedCustodyId_AssetId",
                table: "MaintenanceTickets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ticket_Closure",
                table: "MaintenanceTickets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ticket_Inspection",
                table: "MaintenanceTickets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ticket_Origin",
                table: "MaintenanceTickets");

            migrationBuilder.DropColumn(
                name: "AssetId",
                table: "ServiceActions");

            migrationBuilder.DropColumn(
                name: "ObservedCondition",
                table: "ServiceActions");

            migrationBuilder.DropColumn(
                name: "ClosedAtUtc",
                table: "MaintenanceTickets");

            migrationBuilder.DropColumn(
                name: "ClosedByUserId",
                table: "MaintenanceTickets");

            migrationBuilder.DropColumn(
                name: "LastInspectedAtUtc",
                table: "MaintenanceTickets");

            migrationBuilder.DropColumn(
                name: "LastInspection",
                table: "MaintenanceTickets");

            migrationBuilder.DropColumn(
                name: "ReportedCustodyId",
                table: "MaintenanceTickets");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                table: "MaintenanceTickets");

            migrationBuilder.AlterColumn<Guid>(
                name: "TicketId",
                table: "ServiceActions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Inspection",
                table: "ServiceActions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceAction_ReturnInspection",
                table: "ServiceActions",
                sql: "[Kind]='ReturnInspection' AND [Inspection] IN ('Passed','Failed') AND LEN([Notes])>0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts",
                sql: "([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND (([ResultKind] IN ('Request','Custody') AND [ResultBalance] IS NULL) OR ([ResultKind] NOT IN ('Request','Custody') AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment','Request','Custody')");
        }
    }
}
