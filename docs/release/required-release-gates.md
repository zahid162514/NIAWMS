# Required release gates

Carried forward from Revision 6 R12; historical results are not current acceptance. All gates remain binding in addition to the MVP and UI checklists.

| Gate | Required evidence before release |
|---|---|
| Offline UI and utility regression | Current runner report, 535 UI and 53 utility checks |
| Resource comparison | 64 source checks against R05 (recorded R12 evidence; old comparison tool excluded) |
| Standalone Chromium and contrast | 89 browser fixture and 14 contrast checks; not rendered MVC |
| Source contract inventory | 16 hash/inventory checks, not runtime proof |
| Locked restore, Release build, Domain/Application/Web tests | SDK pinned in global.json and PowerShell; successful current TRX and build |
| SQL Server INT01–INT14, G01–G08 | Explicit isolated database; real transactions, races, permissions and reconciliation |
| Rendered MVC and production role/security tests | Compiled preview then real six-role flows; S01–S14 and negative authorization checks |
| Dependency, secret and unused-code review | Source inventory only; compiler-aware analysis and current vulnerability/secret scans required |
| Physical devices, QR, printing, manual accessibility | Pilot hardware, keyboard and assistive technology, full contrast/reflow checks |
| Performance | Approved staging, 20 distinct readers, 5 min, 5,000 assets, 100,000 movement lines; p95 <=2s and zero unexpected errors |
| Backup/restore, rollback, operator recovery | Isolated recovery rehearsal, actual RPO/RTO, protected keys, approved operators |
| G09/G10, L01–L12 and named UAT | Owner-approved results, no outstanding release blockers |
| Published deployment artifact | Successful validated publish and reviewed migration script; no live deploy implied |

## Execute in order

1. Extract the current development ZIP, preserve a copy and its SHA-256, and use a supported Windows workstation with PowerShell and the SDK pinned in `global.json` (10.0.405, latest patch permitted). Install Node/Python, PostCSS and Playwright/Chromium for offline checks if required. The owner waived the unavailable Checkpoint 05/06 baseline-build prerequisite on 10 December 2026; do not imply those baselines were verified. Current candidate checks and all release gates remain required.
2. From repository root run `python scripts/quality/verify.py --browser --runtime without-sql`. Alternatively run `./scripts/build/validate.ps1 -WithoutSql` directly for the authoritative .NET gate. Preserve the generated TRX directory and actual error messages. Do not continue to SQL acceptance on a failed build. Resolve failures against the exact candidate and rerun affected regressions.
3. Start `./scripts/development/preview.ps1` and run `python scripts/quality/verify.py --preview` against the synthetic loopback host. Repeat the actual rendered workflow matrix in the UI checklist, including administrator scenarios not covered by this smoke tool. Synthetic data is not production acceptance.
4. Follow the [SQL integration handoff](../operations/sql-integration.md). Use an explicitly allowed SQL Server and a fresh unique `Niawms_Test_...` database, not any existing/demo/production database. Set `NIAWMS_TEST_CONNECTION_STRING` and `NIAWMS_TEST_ALLOWED_SERVER` privately. Run `./scripts/build/validate.ps1` and capture TRX. No automatic migration or seeding is introduced by the restructuring. Review real SQL permissions and all eight existing migrations before any separately authorized application of migrations.
5. Complete real identity/session, authorization, stock and custody concurrency, service, import, reports and reconciliation scenarios. Confirm all mismatch indicators are zero and replay does not duplicate operations. Use the existing MVP and security matrices. Run compiler-aware reference checks, dependency vulnerability and secret scans; investigate findings without disclosing secrets.
6. Run the [staging workload](../operations/verification.md) on authorized isolated staging, verify dataset and session identities, and record hardware, actual per-route p95 and errors. Measure real browser reflow, accessibility, camera and printed output. Rehearse protected key recovery, backup/restore and rollback. Record named UAT results.
7. Only after the required gates pass, use `./scripts/release/publish.ps1` locally, review the artifact and idempotent migration SQL, hash them, rehearse staging and complete owner sign-off. Publishing is not deployment. Do not apply migrations to an existing database without explicit review and backup.

For every result record candidate hash, date, environment, command/scenario, expected/actual result, evidence path and responsible reviewer. Unavailable tests stay BLOCKED or NOT RUN; any changed candidate requires affected gates to be repeated. The release owner must decide open organizational items in the [implementation status](../IMPLEMENTATION_STATUS.md). Revision 7 restructuring does not waive these obligations.
