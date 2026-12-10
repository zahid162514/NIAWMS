using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NIAWMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImportProvenanceAndReportIndexes : Migration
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
                name: "ImportBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceSystem = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RecordType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FileHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Digest = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TotalRows = table.Column<int>(type: "int", nullable: false),
                    CompletedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AcceptedRows = table.Column<int>(type: "int", nullable: false),
                    ReplayedRows = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportBatches", x => x.Id);
                    table.CheckConstraint("CK_ImportBatch_Hashes", "LEN([FileHash])=64 AND [FileHash] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%' AND LEN([Digest])=64 AND [Digest] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%'");
                    table.CheckConstraint("CK_ImportBatch_State", "[TotalRows] BETWEEN 1 AND 1000 AND (([CompletedUtc] IS NULL AND [CompletedBy] IS NULL AND [AcceptedRows]=0 AND [ReplayedRows]=0) OR ([CompletedUtc] IS NOT NULL AND [CompletedBy] IS NOT NULL AND [CompletedUtc]>=[CreatedUtc] AND [AcceptedRows]>=0 AND [ReplayedRows]>=0 AND [AcceptedRows]+[ReplayedRows]=[TotalRows]))");
                    table.CheckConstraint("CK_ImportBatch_Type", "[RecordType] IN ('Assets','OpeningStock')");
                    table.ForeignKey(
                        name: "FK_ImportBatches_AspNetUsers_CompletedBy",
                        column: x => x.CompletedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImportBatches_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ImportRows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceSystem = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RecordType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SourceKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RowHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResultKind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ResultBalance = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    OperationReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportRows", x => x.Id);
                    table.CheckConstraint("CK_ImportRow_Hash", "LEN([RowHash])=64 AND [RowHash] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%'");
                    table.CheckConstraint("CK_ImportRow_Result", "([RecordType]='Assets' AND [ResultKind]='Asset' AND [ResultBalance] IS NULL) OR ([RecordType]='OpeningStock' AND [ResultKind]='Movement' AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)");
                    table.ForeignKey(
                        name: "FK_ImportRows_ImportBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "ImportBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImportRows_OperationReceipts_OperationReceiptId",
                        column: x => x.OperationReceiptId,
                        principalTable: "OperationReceipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts",
                sql: "([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND (([ResultKind] IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset','Asset') AND [ResultBalance] IS NULL) OR ([ResultKind] NOT IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset','Asset') AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment','Request','Custody','MaintenanceTicket','MaintenanceAsset','Asset')");

            migrationBuilder.CreateIndex(
                name: "IX_Checkouts_DueAtUtc_Id",
                table: "Checkouts",
                columns: new[] { "DueAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_AtUtc_Id",
                table: "AuditEvents",
                columns: new[] { "AtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_CompletedBy",
                table: "ImportBatches",
                column: "CompletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_CreatedBy",
                table: "ImportBatches",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "UX_ImportBatch_Source_Type_Digest",
                table: "ImportBatches",
                columns: new[] { "SourceSystem", "RecordType", "Digest" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImportRows_BatchId",
                table: "ImportRows",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ImportRows_OperationReceiptId",
                table: "ImportRows",
                column: "OperationReceiptId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ImportRow_Source_Type_Key",
                table: "ImportRows",
                columns: new[] { "SourceSystem", "RecordType", "SourceKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImportRows");

            migrationBuilder.DropTable(
                name: "ImportBatches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts");

            migrationBuilder.DropIndex(
                name: "IX_Checkouts_DueAtUtc_Id",
                table: "Checkouts");

            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_AtUtc_Id",
                table: "AuditEvents");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_Result",
                table: "OperationReceipts",
                sql: "([CompletedAtUtc] IS NULL AND [ResultId] IS NULL AND [ResultBalance] IS NULL) OR ([CompletedAtUtc] IS NOT NULL AND [ResultId] IS NOT NULL AND (([ResultKind] IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset') AND [ResultBalance] IS NULL) OR ([ResultKind] NOT IN ('Request','Custody','MaintenanceTicket','MaintenanceAsset') AND [ResultBalance] IS NOT NULL AND [ResultBalance]>=0)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment','Request','Custody','MaintenanceTicket','MaintenanceAsset')");
        }
    }
}
