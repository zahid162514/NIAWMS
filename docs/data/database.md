# SQL Server database

The authoritative schema is `NiawmsDbContext`, its feature mappings and the eight checked-in EF migrations under `src/NIAWMS.Infrastructure/Persistence/Migrations/`. Generate SQL from that chain; do not maintain a competing handwritten schema or recreate migrations for namespace alignment.

## Tables and ownership

| Area | Tables |
|---|---|
| Identity | AspNetUsers, AspNetRoles, AspNetUserRoles, AspNetUserClaims, AspNetRoleClaims, AspNetUserLogins, AspNetUserTokens |
| Organization / audit | Departments, Employees, AuditEvents |
| Catalog / assets | Categories, CatalogItems, Warehouses, StorageLocations, Assets |
| Quantity inventory | StockBalances, StockMovements, StockMovementLines, OperationReceipts, InventoryCounts, AdjustmentProposals |
| Equipment requests | EquipmentRequests, ApprovalDecisions |
| Serialized custody | Checkouts, AssetCustodies, ReturnRecords |
| Service | MaintenanceTickets, ServiceActions |
| Import provenance | ImportBatches, ImportRows |

EF also maintains `__EFMigrationsHistory`. Identity roles are provisioned by the protected bootstrap operation, not by a seeded password. New development databases contain no application users or real inventory.

## Existing migration chain

1. `20261114043703_InitialIdentityOrganization`
2. `20261114144621_CatalogAssetsLocations`
3. `20261115121605_StockLedgerAndOperationReceipts`
4. `20261115131835_InventoryCountsAndAdjustments`
5. `20261115171159_EquipmentRequestsAndDecisions`
6. `20261115175034_EquipmentCustodyAndReturns`
7. `20261115184033_MaintenanceInspectionDetails`
8. `20261115192629_ImportProvenanceAndReportIndexes`

The five persisted request/custody CLR namespace exceptions remain in place. Current model/snapshot compatibility is tested without SQL; this does not establish equivalence to unavailable Checkpoint 05/06 builds.

## Integrity rules

Quantity stock uses decimal quantities with fixed catalog units and a balance unique per item/bin. Posted movement lines and audit are append-only to the runtime role. Serialized assets use checkout/custody records; the filtered unique open-custody index prevents simultaneous open custody for one asset. Approval does not reserve an asset. Mutable aggregates use SQL rowversion. Operation receipts and import source keys prevent duplicate posting on replay. Application commands enforce actor/scope, independent review and active-master checks inside transactions; SQL constraints are additional enforcement.

Successful stock/custody effects, audit and receipts must commit together. Faults and service holds preserve custody. Use the real SQL integration suites to verify transactions, races, rollback, rowversion, uniqueness and restricted grants. An in-memory or synthetic preview cannot establish these properties.

## Local initialization

The owner authorized this PC's `.\SQLEXPRESS` and fresh `Niawms_Development` / `Niawms_Test_*` targets on 10 December 2026. See [current evidence](../release/checkpoint07-local-integration.md) for actual results. SQL Server 2022 Express RTM was discovered; patching remains required before pilot use.

The owner subsequently requested a substantial synthetic dataset in `Niawms_Development` and a running localhost application. The guarded `tools/NIAWMS.DevelopmentData` console tool now supplies it through real Identity and application services. See [dataset, accounts and safe replay](../operations/local-demo.md) and [latest evidence](../release/checkpoint07-seeded-app.md). This data is for local demonstration, not approved pilot stock/personnel; it must not be relabeled as production data.

After a successful Release build, generate the migration script without applying it:

```powershell
dotnet tool restore
dotnet ef migrations script --idempotent --configuration Release --no-build --project src/NIAWMS.Infrastructure --startup-project src/NIAWMS.Web --output artifacts/migrations.sql
Get-FileHash artifacts/migrations.sql -Algorithm SHA256
```

Review the SQL and record its hash. `scripts/database/initialize-local.ps1` requires explicit server, development database, migration file and its reviewed SHA-256. It uses Windows operator authentication, refuses an existing target and applies the separate runtime role script. Example, replacing the hash placeholder with the reviewed value:

```powershell
.\scripts\database\initialize-local.ps1 -Server '.\SQLEXPRESS' -Database Niawms_Development -MigrationScript artifacts/migrations.sql -MigrationSha256 REVIEWED_64_CHARACTER_SHA256 -TrustLocalCertificate
```

`-TrustLocalCertificate` is an explicit exception for this local development instance's certificate. Pilot SQL must use trusted TLS. The script creates no login, password, application user or data. A failure retains the new database for inspection; do not reset it or blindly rerun against it.

Use a separate Windows runtime identity assigned only to `niawms_runtime`. The current operator is SQL sysadmin and must not become the pilot application identity. Keep migration credentials out of runtime configuration. Bootstrap, migration and runtime configuration are described in [development](../operations/development.md) and [deployment](../operations/deployment.md).

## Review and reconciliation

Retain unique test databases as evidence; never reset an existing database for tests. After imports or recovery, compare approved source counts and each item/bin balance and run `/reports/reconciliation` as WarehouseManager or Auditor. All four mismatch counts must be zero. SQL unavailability must appear as unavailable, not zero. See [loader contract](README.md) and [recovery](../operations/recovery.md).
