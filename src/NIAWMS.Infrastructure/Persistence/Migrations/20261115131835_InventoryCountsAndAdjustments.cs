using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NIAWMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InventoryCountsAndAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Movement_Recipient",
                table: "StockMovements");

            migrationBuilder.AddColumn<Guid>(
                name: "AdjustmentId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CountId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RelatedMovementId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResultKind",
                table: "OperationReceipts",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Movement");

            migrationBuilder.CreateTable(
                name: "AdjustmentProposals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CatalogItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitCode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Delta = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ProposerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RelatedMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    State = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReviewerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecisionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdjustmentProposals", x => x.Id);
                    table.CheckConstraint("CK_Adjustment_Delta", "[Delta]<>0 AND LEN([Reason])>0");
                    table.CheckConstraint("CK_Adjustment_Independent", "[ReviewerId] IS NULL OR [ReviewerId]<>[ProposerId]");
                    table.CheckConstraint("CK_Adjustment_State", "([State]='Submitted' AND [ReviewerId] IS NULL AND [DecidedAtUtc] IS NULL) OR ([State] IN ('Posted','Rejected') AND [ReviewerId] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL AND LEN([DecisionReason])>0)");
                    table.CheckConstraint("CK_Adjustment_Unit", "[UnitCode] IN ('EA','M','KG','L') AND ([UnitCode]<>'EA' OR [Delta]=ROUND([Delta],0))");
                    table.ForeignKey(
                        name: "FK_AdjustmentProposals_AspNetUsers_ProposerId",
                        column: x => x.ProposerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdjustmentProposals_AspNetUsers_ReviewerId",
                        column: x => x.ReviewerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdjustmentProposals_CatalogItems_CatalogItemId",
                        column: x => x.CatalogItemId,
                        principalTable: "CatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdjustmentProposals_StockMovements_RelatedMovementId",
                        column: x => x.RelatedMovementId,
                        principalTable: "StockMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdjustmentProposals_StorageLocations_StorageLocationId",
                        column: x => x.StorageLocationId,
                        principalTable: "StorageLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryCounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CatalogItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitCode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    SnapshotQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SnapshotRowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false),
                    CountedQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    CounterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    State = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ReviewerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryCounts", x => x.Id);
                    table.CheckConstraint("CK_Count_Independent", "[ReviewerId] IS NULL OR [ReviewerId]<>[CounterId]");
                    table.CheckConstraint("CK_Count_Quantity", "[SnapshotQuantity]>=0 AND ([CountedQuantity] IS NULL OR [CountedQuantity]>=0)");
                    table.CheckConstraint("CK_Count_SnapshotVersion", "DATALENGTH([SnapshotRowVersion])=8");
                    table.CheckConstraint("CK_Count_State", "([State]='Draft' AND [CountedQuantity] IS NULL AND [SubmittedAtUtc] IS NULL AND [ReviewerId] IS NULL AND [DecidedAtUtc] IS NULL) OR ([State]='Submitted' AND [CountedQuantity] IS NOT NULL AND [SubmittedAtUtc] IS NOT NULL AND LEN([Reason])>0 AND [ReviewerId] IS NULL AND [DecidedAtUtc] IS NULL) OR ([State] IN ('Posted','Rejected') AND [CountedQuantity] IS NOT NULL AND [SubmittedAtUtc] IS NOT NULL AND LEN([Reason])>0 AND [ReviewerId] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL AND LEN([DecisionReason])>0) OR ([State]='Cancelled' AND [ReviewerId] IS NULL AND [DecidedAtUtc] IS NOT NULL AND LEN([DecisionReason])>0)");
                    table.CheckConstraint("CK_Count_Unit", "[UnitCode] IN ('EA','M','KG','L') AND ([UnitCode]<>'EA' OR ([SnapshotQuantity]=ROUND([SnapshotQuantity],0) AND ([CountedQuantity] IS NULL OR [CountedQuantity]=ROUND([CountedQuantity],0))))");
                    table.ForeignKey(
                        name: "FK_InventoryCounts_AspNetUsers_CounterId",
                        column: x => x.CounterId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryCounts_AspNetUsers_ReviewerId",
                        column: x => x.ReviewerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryCounts_CatalogItems_CatalogItemId",
                        column: x => x.CatalogItemId,
                        principalTable: "CatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryCounts_StorageLocations_StorageLocationId",
                        column: x => x.StorageLocationId,
                        principalTable: "StorageLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_RelatedMovementId",
                table: "StockMovements",
                column: "RelatedMovementId");

            migrationBuilder.CreateIndex(
                name: "UX_Movement_Adjustment",
                table: "StockMovements",
                column: "AdjustmentId",
                unique: true,
                filter: "[AdjustmentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Movement_Count",
                table: "StockMovements",
                column: "CountId",
                unique: true,
                filter: "[CountId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Movement_Recipient",
                table: "StockMovements",
                sql: "([Type]='Receipt' AND [RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NULL AND LEN([BusinessReference])>0 AND [CountId] IS NULL AND [AdjustmentId] IS NULL) OR ([Type]='Issue' AND LEN([Reason])>0 AND [CountId] IS NULL AND [AdjustmentId] IS NULL AND (([RecipientEmployeeId] IS NOT NULL AND [RecipientDepartmentId] IS NULL) OR ([RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NOT NULL))) OR ([Type]='Transfer' AND LEN([Reason])>0 AND [RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NULL AND [CountId] IS NULL AND [AdjustmentId] IS NULL) OR ([Type]='Adjustment' AND LEN([Reason])>0 AND [RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NULL AND (([CountId] IS NOT NULL AND [AdjustmentId] IS NULL) OR ([CountId] IS NULL AND [AdjustmentId] IS NOT NULL)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts",
                sql: "[ResultKind] IN ('Movement','Count','Adjustment')");

            migrationBuilder.CreateIndex(
                name: "IX_AdjustmentProposals_CatalogItemId",
                table: "AdjustmentProposals",
                column: "CatalogItemId");

            migrationBuilder.CreateIndex(
                name: "IX_AdjustmentProposals_ProposerId",
                table: "AdjustmentProposals",
                column: "ProposerId");

            migrationBuilder.CreateIndex(
                name: "IX_AdjustmentProposals_RelatedMovementId",
                table: "AdjustmentProposals",
                column: "RelatedMovementId");

            migrationBuilder.CreateIndex(
                name: "IX_AdjustmentProposals_ReviewerId",
                table: "AdjustmentProposals",
                column: "ReviewerId");

            migrationBuilder.CreateIndex(
                name: "IX_AdjustmentProposals_State_SubmittedAtUtc",
                table: "AdjustmentProposals",
                columns: new[] { "State", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AdjustmentProposals_StorageLocationId",
                table: "AdjustmentProposals",
                column: "StorageLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCounts_CatalogItemId",
                table: "InventoryCounts",
                column: "CatalogItemId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCounts_CounterId",
                table: "InventoryCounts",
                column: "CounterId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCounts_ReviewerId",
                table: "InventoryCounts",
                column: "ReviewerId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCounts_State_OpenedAtUtc",
                table: "InventoryCounts",
                columns: new[] { "State", "OpenedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCounts_StorageLocationId",
                table: "InventoryCounts",
                column: "StorageLocationId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_AdjustmentProposals_AdjustmentId",
                table: "StockMovements",
                column: "AdjustmentId",
                principalTable: "AdjustmentProposals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_InventoryCounts_CountId",
                table: "StockMovements",
                column: "CountId",
                principalTable: "InventoryCounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_StockMovements_RelatedMovementId",
                table: "StockMovements",
                column: "RelatedMovementId",
                principalTable: "StockMovements",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_AdjustmentProposals_AdjustmentId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_InventoryCounts_CountId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_StockMovements_RelatedMovementId",
                table: "StockMovements");

            migrationBuilder.DropTable(
                name: "AdjustmentProposals");

            migrationBuilder.DropTable(
                name: "InventoryCounts");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_RelatedMovementId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "UX_Movement_Adjustment",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "UX_Movement_Count",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Movement_Recipient",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Operation_ResultKind",
                table: "OperationReceipts");

            migrationBuilder.DropColumn(
                name: "AdjustmentId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "CountId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "RelatedMovementId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ResultKind",
                table: "OperationReceipts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Movement_Recipient",
                table: "StockMovements",
                sql: "([Type]='Receipt' AND [RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NULL AND LEN([BusinessReference])>0) OR ([Type]='Issue' AND LEN([Reason])>0 AND (([RecipientEmployeeId] IS NOT NULL AND [RecipientDepartmentId] IS NULL) OR ([RecipientEmployeeId] IS NULL AND [RecipientDepartmentId] IS NOT NULL)))");
        }
    }
}
