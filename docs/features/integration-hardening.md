# SQL integration, hardening and staging

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Current execution — 10 December 2026

The owner additionally requested synthetic database content and execution of the real app. A non-shipping, local-only guarded development console tool provisions per-account generated passwords/TOTP and uses actual authorized application commands for stock, requests, custody and maintenance. Current six-role SQL-backed browser execution passes 123 checks, with a clean post-write reconciliation. The owner explicitly authorized a temporary SQL operator-account exception for localhost synthetic testing; pilot identity separation remains required. See [latest seed/run evidence](../release/checkpoint07-seeded-app.md) and [demo guide](../operations/local-demo.md). No migration, business state machine or production authentication behavior changed.

This PC is the owner-selected pilot host. Current locked Release build, 585 offline tests and all eight real SQL integration suites pass after bounded compilation/test-fixture fixes and .NET 10 servicing. The local development database has the existing eight migrations and runtime role; no new migration or business feature was added. The owner waived unavailable Checkpoint 05/06 baseline builds. Historical equivalence, actual restricted host identity, recovery, device/workload and named UAT remain unaccepted. Use the [current checkpoint report](../release/checkpoint07-local-integration.md), [database reference](../data/database.md) and prepared [deployment](../operations/deployment.md), [recovery](../operations/recovery.md), [support](../operations/support.md) and [user](../operations/user-guide.md) guides.

## Original requirement context (historical status, not current evidence)

**Implementation status: NOT STARTED. Day09 gates: deferred G01–G08; prepare G09, completed on Day10.** Requirements: NFR-01–10 verification; all implemented Must FR regression. Security: S01–S14. Outcome: one SQL-integrated candidate with actual persistence/security evidence; recovery follows before launch on Day10.

## Entry conditions and boundaries

B01–B08 are build-ready; feature scope is frozen. The owner selected local SQL Server for initial integration and this PC as the pilot host; inspect actual version, access and isolation before connecting to any new target. SSMS is optional. Complete all G01–G08 acceptance in dependency order; a passing synthetic SQL suite alone does not satisfy every real Identity/security/operational scenario. Missing dependencies leave deployment/recovery evidence BLOCKED. Do not fabricate a host, backup result or production readiness. Integration fixes defects and operational gaps; it does not add optional features.

## Decisions

| ID | Decision | Reason / consequence |
|---|---|---|
| D09-01 | Build one identifiable artifact and promote that artifact | Rebuilding on production breaks the link between tests and deployed bits |
| D09-02 | Separate runtime, migration and recovery privileges | App compromise must not imply schema/backup administration |
| D09-03 | Additive migrations plus tested prior-artifact compatibility | App rollback is preferred when data/schema remain compatible; no blind down migrations |
| D09-04 | Restore an actual recovery point into an isolated database and run application checks | Backup creation/verification alone cannot demonstrate usable recovery |
| D09-05 | Proposed RPO24h/RTO4h, confirmed with owner | Actual backup cadence, key access and operator response must meet the accepted targets |

## Deployment and release flow diagrams

```mermaid
flowchart LR
    Users[Pilot browsers] --> TLS[Restricted HTTPS endpoint]
    TLS --> App[Single application instance]
    App -->|Runtime principal| SQL[(Production SQL database)]
    App --> Keys[Protected persistent key ring]
    App --> Logs[Redacted logs and health alerts]
    Deploy[Release operator] -->|Migration principal| SQL
    SQL --> Backup[Separate protected backup storage]
    Backup --> Restore[(Isolated restore database)]
    Restore --> Drill[Recovery instance and reconciliation]
```

```mermaid
flowchart TD
    Source[Pinned source and lockfiles] --> Build[Restore build test scan]
    Build --> Artifact[Published artifact plus hashes and migration]
    Artifact --> Stage[Deploy to staging with runtime identity]
    Stage --> Verify[Security integrity device and workload checks]
    Verify --> Recover[Backup restore and rollback rehearsal]
    Recover --> Ready{All mandatory checks pass?}
    Ready -->|Yes| Candidate[Candidate for Day 10 UAT]
    Ready -->|No| Fix[Defect or dependency list]
    Fix --> Build
```

## Environment and release contract

Record actual supported runtime/SQL versions, host OS/service plan, app identity, database identity, canonical URL, trusted proxies, key storage, backup destination and alert owner. Keep values in protected configuration; repository contains names and instructions only. The app must fail safely when required secrets/keys are missing.

Minimum configuration names: `ConnectionStrings__Niawms`, `App__PublicBaseUrl`, `AllowedHosts`, `DataProtection__KeyPath` or selected protected provider, `Operations__ReadOnly`, `Operations__MaintenanceMode`, `Imports__Enabled`, environment and log destination. For cloud services, replace disk assumptions with supported persistent/protected equivalents. No hardcoded cloud/IIS choice until O03 is resolved.

Runtime identity: required business DML only, INSERT/SELECT immutable history, no DDL/db_owner. Migration identity: temporary schema permissions, not configured in the running app. Recovery operator: protected backup/key access. Persist and encrypt data-protection keys with access limited to the app/recovery owner; replacing the publish folder must not discard them.

## Build/check script design

Extend existing `scripts/build/validate.ps1`, not a second conflicting validator. It must execute required tests, reject skipped/missing mandatory SQL tests and return nonzero on failure. Expected commands are in the shared blueprint; pin tools/lockfiles before locked restore.

**PowerShell fail-fast pattern — illustrative script fragment:**

```powershell
$ErrorActionPreference = 'Stop'

function Invoke-Dotnet {
    param([string[]]$CliArguments)
    & dotnet @CliArguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet command failed with exit code $LASTEXITCODE"
    }
}

if ([string]::IsNullOrWhiteSpace($env:NIAWMS_TEST_CONNECTION_STRING)) {
    throw 'An isolated SQL test connection is required; tests cannot be skipped.'
}

Invoke-Dotnet -CliArguments @('restore', 'NIAWMS.sln', '--locked-mode')
Invoke-Dotnet -CliArguments @('build', 'NIAWMS.sln', '-c', 'Release', '--no-restore')
Invoke-Dotnet -CliArguments @('test', 'NIAWMS.sln', '-c', 'Release',
    '--no-build', '--logger', 'trx', '--results-directory', 'artifacts/test-results')
```

Add validation that the configured SQL server/database is allowlisted for tests, not simply present. Parse newly produced reports for nonzero expected test counts, failures and skipped mandatory cases. Avoid counting stale TRX files as current results: use a unique run directory. Scan dependencies and interpret severity; a successful scanner exit alone is not a clean scan. Never print the connection-string value.

**Release manifest shape — populate only from actual execution:**

```json
{
  "status": "NOT_VERIFIED",
  "commit": null,
  "artifactSha256": null,
  "migrationId": null,
  "migrationSha256": null,
  "testRunId": null,
  "stagingEnvironment": null,
  "restoreEvidence": null,
  "blockingFindings": []
}
```

Empty findings does not imply a completed review; status/evidence must establish that checks ran. Hash published content/package and reviewed SQL, not a directory name. Record package/SDK versions and configuration identifiers without secrets.

## Security and integrity verification order

1. Run fresh/upgrade migrations on disposable/restored staging data. Inspect generated SQL for dropped columns or unintended destructive changes.
2. Run all functional/domain/Web tests and INT01–14 on SQL Server. Repeat deterministic race cases with independent connections; collect actual counts.
3. Exercise S01–14: account recovery/revocation/MFA, scope/overposting/CSRF, XSS/injection inputs, secrets, runtime DB rights, transport/headers/proxy trust, audit and health leakage.
4. Verify production exception handling, no diagnostic endpoints, request limits, bounded lists and key persistence through restart.
5. Test actual device QR flow and keyboard/errors. Run agreed staging load (proposed 5,000 assets, 100,000 movement lines, 20 concurrent read users, 5 minutes, p95<=2s); record host resources. Measure rather than claim performance.
6. Fix blocking findings, rerun affected tests and the final release checks. No unresolved High/Critical, broken authorization, corrupt stock/custody or recovery failure.

## Recovery and rollback implementation

Use the selected database platform's supported mechanism. Self-managed SQL backup/restore and managed SQL point-in-time restore are distinct procedures; document the chosen one with actual target identifiers and safe command parameters.

Rehearsal: establish a reconciled checkpoint; allow the scheduled backup to complete; record backup time; restore to a fresh isolated database; supply protected encryption/data-protection keys/config; start an isolated app; verify login/MFA, scope, asset/custody/audit, ledger reconciliation and a synthetic transaction. Record elapsed recovery and checkpoint age against accepted RPO/RTO. Test backup failure/staleness alert routing to a named person.

Deployment rehearsal: enter maintenance/read-only mode and drain writes/imports; take a recovery point; apply reviewed migration with migration identity; deploy the artifact; check readiness/auth/reconciliation; re-enable writes only after smoke checks. Prove the read-only switch applies to application commands and operator import modes, not just UI buttons.

Rollback: demonstrate the previous artifact on the migrated schema if compatible. Otherwise choose a tested forward fix or controlled recovery. Preserve the failed/current database before restore and reconcile post-backup accepted transactions. Do not automate a destructive restore/down migration after real writes without an explicit recovery decision. See the shared [recovery checklist](../release/MVP_ACCEPTANCE_AND_LAUNCH.md).

## Files, tasks and exit checks

Create/update `scripts/build/validate.ps1`, `scripts/release/publish.ps1`, selected-host deployment configuration, `docs/operations/deployment.md`, `recovery.md`, `support.md`, `user-guide.md`, `docs/evidence/release-manifest.md`. A production deployment script must require explicit environment/target parameters and validate artifact/migration identity; defaults must not select production.

- [ ] Required tests ran on the exact candidate, with no missing SQL evidence.
- [ ] No blocking security/integrity issue; findings have repro, fix and verification.
- [ ] Runtime cannot alter schema/ledger history; TLS/keys/secrets/restart checks pass.
- [ ] Backup scheduled run and separate restore succeed with measured RPO/RTO evidence.
- [ ] Prior-artifact rollback or accepted recovery path demonstrated.
- [ ] Actual phone/keyboard and agreed workload results recorded; health/backup alert reaches owner.
- [ ] Manifest identifies tested artifact, migration, configuration and reports.
