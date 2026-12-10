# Checkpoint 07 local integration — 10 December 2026

This initial record describes the build/integration work before seeding. The subsequent owner-requested seeded real application and new candidate are recorded in [seed/run evidence](checkpoint07-seeded-app.md); use that record for current database contents and runtime results. Hashes and command results below remain evidence for their original candidate.

**Current candidate: build and automated local verification pass. Pilot/deployment: NO-GO.** This record supersedes the packaged execution status, not its immutable historical manifests. The owner waived unavailable Checkpoint 05/06 builds, authorized fresh local SQL Express development/test databases and selected this PC as the intended pilot host. Historical compiled equivalence and a tested prior rollback artifact remain unavailable.

## Candidate and environment

| Item | Recorded value |
|---|---|
| Original Checkpoint 07 ZIP SHA-256 | `dfe6d5b5a9aacd77c2fabb8302ad4ee6d525c3f942a229a48122090ab76625b4` |
| Current implementation inventory SHA-256 | `4025facabf048b5eb553a2960465ee4f3a36711bdb154c2379ce06a6674813f0` |
| Inventory definition | 459 source/test/tool/script/configuration files; excludes docs, bin/obj, artifacts and Python caches. Sorted `path sha256` UTF-8 lines with LF; inventory at `artifacts/quality/candidate-files.json` |
| Source control | Extracted ZIP; no `.git` metadata, commit/history or external CI execution available |
| Host | Windows 11 build 26200, x64; Windows PowerShell 5.1 |
| SDK / installed runtime | .NET 10.0.405 / ASP.NET Core and .NET runtime 10.0.16 |
| Application packages / EF tool | Explicit .NET/EF package references and local EF tool pinned to 10.0.16; lockfiles regenerated then locked restore verified |
| Source/browser tools used | Portable Node 22.24.0, Python 3.14.2, pinned requirements-dev.txt, installed Microsoft Edge via `NIAWMS_CHROME` |
| SQL | `.\SQLEXPRESS`, SQL Server 2022 Express RTM `16.0.1000.6`, Windows authentication; operator is sysadmin |

The selected SQL build needs servicing before pilot use. Tool ZIPs/dependencies were installed under the user's local `Niawms/verification-tools` directory, outside source. Downloaded-script/manifest Internet-zone restrictions were handled for reviewed files with a process-scoped PowerShell policy override and manifest unblock; no machine-wide execution-policy change.

## Changes

- Updated SDK/ASP.NET Core/EF pins to the serviced .NET 10 patch. Original locked restore failed on Identity 10.0.15 advisory [GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc); vulnerability auditing remains enabled.
- Fixed dashboard compilation by qualifying the reporting Dashboard type inside the Dashboard namespace and renaming the Razor `page` local that collided with the directive. Kept nullable unit display consistent when constructing the stock-review preview. No command/state-transition logic changed.
- Corrected SQL test fixtures: register IConfiguration for import policy, assert EF's DbUpdateException with an IOException inner cause for command-interceptor faults, and use the actual post-count balance 23 in the stale/zero-count scenario. Rollback, rowversion, ledger and independent-review checks remain enforced.
- Made the namespace guard compare exception paths with POSIX separators on Windows and made browser fixture text reads explicitly UTF-8. Dashboard static checks follow the renamed Razor local; their count is unchanged. Updated the Node pin to the 22.24.0 version used for this verification.
- Added explicit-target, hash-checked fresh local database initialization and database/deployment/recovery/support/user documentation. Recorded the owner waiver in AGENTS.md/current requirements instead of inventing unavailable baseline results.
- All **17 migration/designer/snapshot source files are byte-identical** to the pre-work inventory. The five persisted Domain entity namespace exceptions remain. No new EF migration or feature was added.

## Commands and actual results

The authoritative successful runtime command was:

```powershell
# Process-local, fresh allowlisted synthetic SQL target; no password involved.
$env:NIAWMS_TEST_ALLOWED_SERVER = '.\SQLEXPRESS'
$env:NIAWMS_TEST_CONNECTION_STRING = 'Server=.\SQLEXPRESS;Database=Niawms_Test_' + [guid]::NewGuid().ToString('N') + ';Integrated Security=true;Encrypt=true;TrustServerCertificate=true'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/build/validate.ps1
```

The certificate exception was used only for this explicitly local development/test instance. Pilot SQL TLS remains unaccepted. Final reports: `artifacts/test-results/778975083d9245118e116f1e8b628389/`; command log: `artifacts/quality/checkpoint07-sql-second.log`.

| Check | Expected / actual |
|---|---|
| Tool restore + locked solution restore + Release build | PASS; zero build warnings/errors |
| Domain tests | 83 passed, 0 failed/skipped |
| Application tests | 172 passed, 0 failed/skipped |
| Web tests | 330 passed, 0 failed/skipped; includes current EF model/snapshot compatibility and scoped personnel DI |
| SQL integration | 8 passed, 0 failed/skipped; Identity, catalog, INT01-14 stock/review/custody/service/report/import suites |
| Source/browser/compiled preview runner | 28 suites passed, 0 blocked/failed; 1,383 reported assertions |
| Dependency vulnerability scan | 10 projects scanned; no direct/transitive vulnerable packages reported |
| Limited working-tree credential-pattern scan | No matching private-key/token patterns; no Git-history audit possible |
| Migration source integrity | 17/17 unchanged from pre-work hashes |
| Fresh initializer success / existing target refusal / wrong-hash refusal | All verified; wrong hash created no database |

SQL suites use actual engine transactions, concurrent connections, filtered uniqueness and rowversion, injected failures, append-only/runtime grants and synthetic fixtures. They do not establish actual-host Identity/UI, workload, recovery or named-user acceptance. The successful SQL run used base `Niawms_Test_7e4572f0e6a44c49be2b9465c2103b95` plus seven module-suffixed databases. The earlier `Niawms_Test_7019a5b15ac3421394e438e317cbc13c` family is retained with its failed-run evidence; no database was reset or dropped.

Browser verification used a separately running Release PreviewHost and:

```powershell
python scripts/quality/verify.py --browser --preview --output artifacts/quality/local-browser-preview-results.json
```

The command used the portable executables on the process PATH and `NIAWMS_CHROME` pointing to installed Edge. Results include 535 source UI, 53 utility, 12 personnel guard, 526 namespace guard, 48 foundation browser, 53 responsive browser, 11 recovery browser, 39 UI acceptance browser and 106 compiled-preview checks; two runner/inventory self-test suites also passed. The foundation HTTP fixture is no longer blocked on this workstation. Preview checks covered five synthetic roles and 320/390/1280px asset/report/allowed stock pages; they are not real authentication, physical-device or manual-accessibility acceptance.

Dependency command: `dotnet list NIAWMS.sln package --vulnerable --include-transitive --format json --no-restore`. Evidence: `artifacts/quality/dependency-vulnerabilities.json`, `integrity-and-dependencies.json`, `credential-pattern-scan.json`, `change-summary.json`, plus the machine summary beside this report. Raw evidence is ignored local output; preserve it with this candidate.

## Database effects

Generated, inspected and applied the existing eight-migration chain to **new** `Niawms_Development`. Migration SQL: `artifacts/migrations.sql`, SHA-256 `a01cc7df10e139cf8e5549dee98fb46aef287279761c76bc2bd735ecfe087549`. No table/column drop, data deletion or truncate statement was found in the generated upgrade script. Existing constraint evolution is retained from the reviewed migration chain.

The first SQLCMD application failed because QUOTED_IDENTIFIER was off. Inspection showed only the empty EF history table and zero applied migrations; the first schema transaction had rolled back. Enabled SQLCMD `-I`, then applied the same reviewed idempotent script to that known newly created target, without reset or data deletion. The initializer now sets `-I`; a separate fresh `Niawms_Development_InitializerVerification` also initialized successfully.

Final development state: **8 applied migrations, 31 tables including EF history, `niawms_runtime` role, zero application users and zero seeded stock**. Permission SQL was applied. No runtime Windows login/user was provisioned, no admin password was created, and no runtime connection was persisted with operator privileges. Evidence: `artifacts/quality/development-database-state.log`, `development-database-migrations.log` and `database-initializer-*.log`. Initial failure output is retained separately.

## Remaining work and owner input

| Next work | Dependency / acceptance |
|---|---|
| Restricted app identity on this PC | Provide/approve a separate Windows runtime identity; assign only niawms_runtime, verify legitimate app writes and denied DDL/history mutation under that identity |
| SQL/host servicing | Patch SQL Express, record supported build; configure persistent restricted keys and trusted HTTPS/network identity for intended browsers/phones |
| First administrator | Operator runs existing private interactive bootstrap, chooses password locally, completes personal-password change/MFA/recovery; never send passwords/codes in chat |
| Pilot scope and users | Workflow/site owner, named role holders/independent reviewers and approved minimal employee/asset/opening-stock source remain not supplied |
| Backups and recovery | Name support/recovery owner, approve backup destination separate from this PC, retention and RPO/RTO; demonstrate scheduled backup, isolated restore and tested rollback |
| Operational acceptance | Real role-separated Identity/session/security workflows, device/printed QR/manual accessibility, 20-user representative workload, named UAT and all remaining G/L gates |
| Release artifact / deployment | Validated published artifact, migration/config hashes, actual CI where required, concrete host readiness and outstanding operational sign-off; no publish/deployment claimed here |

The user selected this PC but has not supplied the organizational and recovery decisions above. Independent local work is complete for this candidate; dependent operational setup remains open. No production database, real import, live deployment or operational sign-off was performed.
