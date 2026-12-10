# Pilot data loader and reconciliation

Day08 implements construction only. **Do not run the loader against SQL until Day09.** The checked-in [assets](assets.synthetic.csv) and [opening stock](opening-stock.synthetic.csv) examples contain synthetic records only. Never apply them to the real pilot or commit real source files, personnel, passwords, exports or backups.

The production entry point is the published `NIAWMS.Web.dll`, using its ordinary configuration and registrations. Console mode returns before starting any web listener. There is no import HTTP endpoint. Use a restricted terminal and a protected SQL configuration file/provider; credentials are prompted without echo. Passwords, authenticator codes, actor IDs and connection overrides are rejected as import arguments. SSMS is optional. Local SQL Express is verified and this PC is the selected pilot host; servicing, restricted runtime account and operational setup remain pending. See [current integration evidence](../release/checkpoint07-local-integration.md). Real pilot data approval/import remains outstanding.

## Preparation

1. Review the exact artifact, migration SQL and separate migration/runtime identities. On Day09 apply the reviewed migration chain to a fresh isolated rehearsal database. Never reset an existing database for tests.
2. Use authorized account/organization/catalog screens to prepare active departments, linked employees, catalog categories/items and the pilot warehouse/bins. Identity/personnel/master CSV modes are not implemented. Administrator has no warehouse bypass.
3. Prepare a UTF-8 CSV outside Git and outside the web root with the exact headers below. Preserve stable source namespace and source keys. Copy the synthetic templates to protected temporary storage only for an isolated rehearsal.
4. The operator must have an active account/employee/department, a changed personal password, MFA enrollment and the existing asset-management or stock-posting permission. Login uses Identity password verification, lockout/access-failure counters and authenticator verification. It creates a private 30-minute console session; each command reloads access/security-stamp/version and current roles/person scope. No cookie login or arbitrary actor flag is used.

## Exact formats

Asset columns: `SourceKey,ItemCode,AssetTag,SerialNumber,Make,Model,LocationCode,Condition`. Make/model are mandatory because the ordinary registration command requires them; serial is optional. Condition accepts named Good, Fair, Damaged or MissingComponents values. Unsafe conditions create unavailable assets through normal domain rules. Item must use serialized tracking. Tags, codes and source keys normalize to uppercase ASCII letters/digits/hyphen/underscore, 1–64 characters. A location code must resolve unambiguously within the pilot warehouse.

Opening stock columns: `SourceKey,ItemCode,LocationCode,Quantity,Reference`. Supply a separate explicit `--business-date yyyy-MM-dd`, not later than the current Dhaka date and not before 2000. Quantity is positive invariant decimal, up to three decimal places and the decimal(18,3) bound; EA requires whole units. References are mandatory, maximum 100 characters. Items must use quantity tracking. Whole-file cumulative stock additions are checked against existing balances and bounds. Quantities retain the catalog unit; no totals combine EA, M, KG or L.

Limits: 2 MiB, 1,000 data records, 4,096 characters per CSV record, 500 per field; strict UTF-8, exact ordered headers, normal CSV quoted commas/newlines/escaped quotes. Diagnostics report physical starting line and rule code, never the raw source row. No Excel/XLSX or web uploads are accepted.

## Dry-run and apply on Day09

Run from the protected publish/configuration directory. These are command templates, not evidence of execution:

```powershell
# Credentials are prompted interactively, never added here.
dotnet .\NIAWMS.Web.dll --pilot-import assets --file 'C:\ProtectedPilot\assets.csv' --source PILOT-SITE
dotnet .\NIAWMS.Web.dll --pilot-import opening-stock --file 'C:\ProtectedPilot\opening.csv' --source PILOT-SITE --business-date 2026-11-16
```

Dry-run authenticates, parses and validates every record/reference/provenance key and writes **no import/business/audit records**. Identity authentication can update password-hash/lockout bookkeeping; “no writes” refers to the data import, not Identity security processing. Any validation error prevents the entire file from applying.

For apply, configure the target application's protected configuration with `Imports:Enabled=true`, `Operations:MaintenanceMode=true` and `Operations:ReadOnly=false`. The web instance must use the same maintenance configuration, stop accepting work, and drain in-flight requests before the operator starts. A console switch cannot change these settings. `ReadOnly=true` blocks apply even in maintenance mode. Add `--apply` to the reviewed command. Apply repeats the whole-file validation and checks permission/configuration again for each atomic row and batch update. Disable imports and restore normal operation only after reconciliation. All active instances must share the maintenance setting; distributed maintenance coordination is not implemented for this single-instance pilot.

The file SHA-256 identifies exact input bytes. Canonical row SHA-256 hashes a fixed JSON string-array encoding of source/type/key, normalized business fields and opening business date; numeric spelling/case normalization cannot create extra stock. `(SourceSystem,RecordType,SourceKey)` is database-unique across files/operators. Same key/hash returns its existing business result. A changed row hash is `ImportSourceConflict`; stop and review the source. Do not invent a new namespace/key to bypass it.

Each row reserves an operation receipt, stages the ordinary authorized asset/stock operation, immutable ImportRow and success audit in one serializable transaction. Asset imports share normal registration staging; opening stock uses ordinary receipt posting. No business change commits without its provenance. Batch metadata starts separately so an interrupted batch can remain visibly incomplete. Per-row effects remain committed; this is deliberately resumable, not an all-or-nothing batch transaction. Changes/concurrency after preflight can stop apply after earlier valid rows; recheck and resume the identical source.

Ctrl+C stops between atomic rows. On failure/unknown acknowledgement, inspect durable provenance then rerun the exact source/file/date. Matching rows replay; changed rows conflict. Completed batches are immutable in the application. Batch AcceptedRows counts newly created provenance anchored to that batch, including rows committed before interruption; ReplayedRows is TotalRows minus AcceptedRows. A different file layout can form a new batch whose rows all replay. Per-attempt console totals distinguish newly applied/replayed rows. There are no stored failure rows containing raw CSV data; rejected-row codes are terminal output only. Protect any retained operator evidence.

## Consistency checkpoint

WarehouseManager/Auditor can open `/reports/reconciliation`. SQL executes read-only serializable checks in one transaction: full outer balance/ledger comparison (including ledger pairs missing a balance), duplicate open custody, checkout/request/custody/return alignment, and transfer line count/net zero. All four counts must be zero. The check never repairs records; a mismatch blocks launch. A failed/deadlocked query is unavailable, never a zero result.

Compare approved source row counts and each item/bin quantity with imported results and verify assets by tag. `ImportBatch`/`ImportRow`, receipts and audit retain operator/result provenance. Record only redacted aggregate evidence in [the import report](import-report.md). Day09 must verify real SQL atomicity, global source-key races, rowversion, permissions and actual Identity/MFA/session revocation. Synthetic fixtures and SQL generation cannot satisfy G08.
