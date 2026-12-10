# Checkpoint 07 seeded real application — 10 December 2026

**Result: substantial synthetic SQL data created, real localhost application running, 593 .NET tests and 123 live-browser checks passed. Pilot/deployment remains NO-GO.** This supersedes the earlier empty-development-database state in the [initial integration record](checkpoint07-local-integration.md). Instructions for opening the app and privately retrieving a demo account are in the [local demo guide](../operations/local-demo.md).

## Authorization and boundaries

The owner requested seeded data and execution/error correction of the project. After being told the current Windows account is SQL sysadmin and this Windows session cannot create a separate account, the owner explicitly authorized that account **temporarily for the synthetic localhost demo**. No network deployment, mixed SQL authentication, OS-account creation or production identity exception is implied. Pilot still requires a separate restricted runtime identity and all G/L gates.

The development seeder is a separate non-shipping tool under `tools/NIAWMS.DevelopmentData`, referenced by the solution but never by the Web project. Web startup, production authentication, migrations, application interfaces and business state machines are unchanged. No fake actor/authentication handler or database-failure fallback was introduced. The tool authenticates its fixture actors through actual password/TOTP `OperatorSession` validation and uses the existing authorized use cases.

## Seeded database

Target: this PC's `.\SQLEXPRESS`, exact database `Niawms_Development`. Existing eight migrations and 31 tables were retained. Every person, asset, reference and transaction in this dataset is synthetic.

| Area | Final recorded count after browser posting |
|---|---|
| Accounts / departments / employees | 17 / 6 / 48 |
| Categories / pilot warehouses / bins | 8 / 1 / 16 |
| Catalog items / serialized assets | 32 / 240 |
| Stock balances / movements | 64 / 225 |
| Counts / adjustment proposals | 16 / 16 |
| Equipment requests | 84; 12 each Draft, Submitted, Approved, Rejected, Cancelled, Issued and Closed |
| Custody / open custody / inspected returns | 24 / 12 / 12 |
| Maintenance fault tickets | 18, including six damaged-return faults |
| Audit events / completed operation receipts | 1,000 / 549 |
| Balance, duplicate custody, checkout, transfer mismatches | **0 / 0 / 0 / 0** |

The initial seed posted 224 stock movements, 999 audit events and 548 receipts. Browser testing added exactly one designated three-unit receipt; repeating its key returned the saved result without adding a second movement. Missing-CSRF-token submission was rejected. A final application reconciliation and receipt-completion check passed.

The seeder first encountered the existing `PilotWarehouseAlreadyExists` rule when attempting multiple warehouses. Its dataset plan was corrected to the frozen one-warehouse scope with 16 bins, and recorded completed steps resumed without reset/deletion. Initial compile issues in the new tool were corrected before data execution. No production defect or business-rule change was needed for the final passing application smoke.

## Account and seed safety

- Each fixture account has a different randomly generated password and verified TOTP key. The six ordinary application roles remain separate; independent stock review uses a different warehouse-manager account. Administrator has no warehouse-role bypass.
- Credentials and the step journal are encrypted using Windows DPAPI for the current Windows user, outside the repository at `%LOCALAPPDATA%\Niawms\development-data\accounts.dpapi`. No plaintext credential file, token/cookie export, seeded default password or password in source/log/chat was created.
- The private `demo-account.ps1` viewer rejects redirected output. Its refusal was exercised without revealing account secrets.
- The seed tool accepts only the exact local SQL Express/development-database allowlist. It refuses a remote server and a production database name before connecting; both refusal commands were exercised.
- A fresh seed requires migrated empty business tables, then stores a dataset-identity marker in database extended properties. Resume requires the matching protected local journal; concurrent seed writers are excluded by a file lock. No migration, delete or database-reset option exists.
- A second complete `--seed` run preserved every recorded count exactly. The owner-requested development database and all isolated integration databases were retained.

## Actual commands and evidence

```powershell
dotnet restore NIAWMS.sln --locked-mode
dotnet run --project tools/NIAWMS.DevelopmentData -c Release --no-build --no-restore -- --seed --server '.\SQLEXPRESS' --database Niawms_Development
```

The authoritative runtime validation was rerun with `scripts/build/validate.ps1`, a fresh unique `Niawms_Test_*` base and exact local allowlist. Result: locked restore and Release build pass with zero warnings/errors; Domain 83, Application 172, Web 330 and Integration 8 pass, zero failures/skips. Reports: `artifacts/test-results/ef0d0d5b9d7348f08a6e2ad08a931811/`; log: `artifacts/quality/seed-runtime-validation.log`.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/development/run-local-demo.ps1
python scripts/quality/check-development-app.py
dotnet run --project tools/NIAWMS.DevelopmentData -c Release --no-build --no-restore -- --verify --server '.\SQLEXPRESS' --database Niawms_Development
```

The browser command used the local Python 3.14.2/Playwright environment and installed Edge through `NIAWMS_CHROME`. All **123 checks passed** across actual admin, warehouse manager/operator, department manager, employee and auditor sessions: password/TOTP sign-in, permitted pages, direct forbidden routes, CSP/nosniff, locally served CSS/JS/fonts, populated mobile layout, real receipt posting/replay and CSRF rejection. Login rate limiting remained enabled and the checker paced its requests. The certificate exception used by browser automation is fixed to this local development target.

The current source runner also passes all **23 requested source suites**, including 533 namespace assertions after adding the seven development-tool C# files. The current vulnerability scan covers all 11 solution projects and reports no vulnerable direct/transitive packages. Original standalone-browser/preview evidence remains in the initial record; it is not represented as a new execution here.

Raw local evidence:

- `artifacts/quality/development-data.json`: final aggregate counts and reconciliation.
- `development-data-seed*.log`, `development-data-before-replay.json`, `development-data-replay.log`: seed/resume and unchanged complete replay.
- `development-data-target-refusal.log`, `development-data-database-refusal.log`, `development-data-output-refusal.log`: target/output refusal checks.
- `development-app-smoke.json`, `development-app-smoke.log`: actual real-app checks, no credentials/session exports.
- `development-dashboard-desktop.png`, `development-assets-mobile.png`: authenticated synthetic-data screenshots, no password/MFA screens.
- `seed-source-results.json`, `seed-dependency-vulnerabilities.json`: current source and dependency results.
- `development-app-process.json`, `development-app.stdout.log`, `development-app.stderr.log`: exact local process and startup/error logs. No unhandled application exception was recorded in this smoke run; expected denied-action/anti-forgery logs are retained.

The selected app is listening on **https://localhost:7243** and HTTP redirect port 5243, with both ports bound only to `127.0.0.1` / `::1`. Configuration exists only in the spawned process environment; no operator connection was saved in appsettings/user secrets. A reviewed helper's Windows downloaded-file marker was unblocked so the private local scripts can run under the existing RemoteSigned policy; machine-wide policy was not changed.

The launcher correctly refused an already occupied port. The stop helper then stopped only the recorded matching process, and the launcher restarted the same artifact successfully. Strict HTTPS login and health again returned 200; the new process is left running. Prior browser-session application logs were retained as `development-app-browser.stdout.log` / `.stderr.log`; restart checks are in `development-restart-verified.json`.

## Remaining limits

Windows initially did not trust the development HTTPS certificate. The owner approved the standard Windows confirmation from `dotnet dev-certs https --trust`. The command completed successfully; `dotnet dev-certs https --check --trust` now confirms trust. Login and `/health/live` both returned HTTP 200 through strict HTTPS requests **without bypassing certificate validation**. Evidence: `artifacts/quality/development-https-verified.json` and `development-https-trust.log`.

This is representative demo content, not the 5,000-asset/100,000-line workload or approved personnel/opening-stock import. Current-source identity is recorded in the companion verification summary; old initial-candidate hashes are historical. SQL security servicing, restricted pilot runtime identity, real data/owners, scheduled backup/restore/rollback, physical device/accessibility/workload and named UAT remain required before pilot use. Synthetic demo accounts/data must not become the real pilot dataset.
