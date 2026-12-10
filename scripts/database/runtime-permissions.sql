-- Run against the intended database using the separate deployment identity,
-- after migrations. Review with the DBA. No login/user is created automatically.
-- SQLCMD mode required: supply -d <database> -v TargetDatabase=<the same database>.
IF DB_NAME() <> N'$(TargetDatabase)' THROW 51000, 'The selected database does not match the explicit target.', 1;
IF DATABASE_PRINCIPAL_ID('niawms_runtime') IS NULL CREATE ROLE niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.AspNetUsers TO niawms_runtime;
GRANT SELECT ON dbo.AspNetRoles TO niawms_runtime;
GRANT SELECT ON dbo.AspNetRoleClaims TO niawms_runtime;
GRANT SELECT, INSERT, DELETE ON dbo.AspNetUserRoles TO niawms_runtime;
GRANT SELECT ON dbo.AspNetUserClaims TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.AspNetUserTokens TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.Departments TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.Employees TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.AuditEvents TO niawms_runtime;
DENY UPDATE, DELETE ON dbo.AuditEvents TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.Categories TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.CatalogItems TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.Warehouses TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.StorageLocations TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.Assets TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.StockBalances TO niawms_runtime;
DENY DELETE ON dbo.StockBalances TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.OperationReceipts TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.InventoryCounts TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.AdjustmentProposals TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.Checkouts TO niawms_runtime;
DENY UPDATE, DELETE ON dbo.Checkouts TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.AssetCustodies TO niawms_runtime;
REVOKE UPDATE ON dbo.AssetCustodies FROM niawms_runtime;
GRANT UPDATE (ClosedAtUtc) ON dbo.AssetCustodies TO niawms_runtime;
DENY DELETE ON dbo.AssetCustodies TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.ReturnRecords TO niawms_runtime;
DENY UPDATE, DELETE ON dbo.ReturnRecords TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.MaintenanceTickets TO niawms_runtime;
DENY DELETE ON dbo.MaintenanceTickets TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.ServiceActions TO niawms_runtime;
DENY UPDATE, DELETE ON dbo.ServiceActions TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.EquipmentRequests TO niawms_runtime;
DENY DELETE ON dbo.EquipmentRequests TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.ApprovalDecisions TO niawms_runtime;
DENY UPDATE, DELETE ON dbo.ApprovalDecisions TO niawms_runtime;
DENY DELETE ON dbo.InventoryCounts TO niawms_runtime;
DENY DELETE ON dbo.AdjustmentProposals TO niawms_runtime;
DENY DELETE ON dbo.OperationReceipts TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.StockMovements TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.StockMovementLines TO niawms_runtime;
DENY UPDATE, DELETE ON dbo.StockMovements TO niawms_runtime;
DENY UPDATE, DELETE ON dbo.StockMovementLines TO niawms_runtime;
GRANT SELECT, INSERT, UPDATE ON dbo.ImportBatches TO niawms_runtime;
DENY DELETE ON dbo.ImportBatches TO niawms_runtime;
GRANT SELECT, INSERT ON dbo.ImportRows TO niawms_runtime;
DENY UPDATE, DELETE ON dbo.ImportRows TO niawms_runtime;
-- Add the explicitly provisioned runtime database user to this role separately.
-- Do not also grant db_owner/db_ddladmin or use migration credentials in the app.
