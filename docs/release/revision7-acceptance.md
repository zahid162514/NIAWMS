# Revision 7 checkpoint 07 — acceptance

**Deployment: NO-GO. Current softer-forms candidate passes the locked Release build, 585 offline tests, 27 source/browser suites and 69 focused sign-in/reset checks.** Current operational-layout results are recorded in the [latest UI refinement](checkpoint07-soft-forms.md). The eight SQL suites passed on the earlier seeded candidate and the 123-check posting regression passed on the preceding form/table candidate; neither was rerun for this CSS-only refinement. On 10 December 2026 the owner waived the unavailable Checkpoint 05/06 build prerequisite, authorized fresh local SQL Express databases and selected this PC for the pilot. The owner subsequently requested synthetic data and explicitly allowed a temporary operator-account exception for localhost demo testing. Neither unavailable archive is a verified rollback baseline. [Prior UI audit](checkpoint07-form-table-audit.md), [seed/run evidence](checkpoint07-seeded-app.md), [initial integration](checkpoint07-local-integration.md), [required release gates](required-release-gates.md), [MVP gates](MVP_ACCEPTANCE_AND_LAUNCH.md) and [UI checklist](REVISION5_UI_ACCEPTANCE.md) remain binding.

## Implemented

- Aligned 49 declaration files (114 types): Application 23, Infrastructure 7, Web 19. Updated 146 existing C#/Razor files including declarations, imports, qualified references, tests and preview composition. The existing source lines match after normalizing only namespace/import/qualified-name changes and blank lines.
- `RequestPerson` moved to `NIAWMS.Application.Organization`. No signature fields, SQL lookup, DI lifetime, permission or business logic changes intended. Public qualified type identities change; external consumers require migration and recompilation.
- Five persisted Domain entity files retain `NIAWMS.Domain.EquipmentOperations`; all EF migration and snapshot files are byte-identical. No new migration. Actual EF equivalence remains unverified.
- Added a source guard and `NamespaceModelCompatibilityTests`; both now pass on Windows with the current candidate. See [namespace ownership](../architecture/namespace-ownership.md), the original [mapping](checkpoint07-namespace-manifest.json) and historical [verification](checkpoint07-verification.json).

## Current softer-forms verification — 10 December 2026

The owner requested a less boxy sign-in and shared input design. Four CSS files changed; all non-CSS implementation, migrations and existing test assertions match the preceding UI inventory. The [current report](checkpoint07-soft-forms.md) and [machine record](checkpoint07-soft-forms-verification.json) bind the actual commands/results to the new candidate.

- Locked Release validation: zero warnings/errors; 585 offline tests passed, none skipped. Reports: `artifacts/test-results/1d6f0c7dbf404260a59478f0bb46baf4/`.
- Source/standalone browser runner: 27 suites and 1,284 assertions passed.
- Focused real public forms: 69 checks passed at four viewport widths, including labels, field sizing, keyboard focus, reveal/hide, inset geometry, forced colors, reduced motion and no-JavaScript fallback.
- Real-role operational forms/tables: 94 rendered cases and 464 checks passed; no page overflow, duplicate IDs, unlabeled visible fields or broken description references.
- No business posting or database mutation in this CSS refinement. Isolated SQL suites, six-role posting and compiled preview were not requested; prior evidence remains scoped to its recorded candidate.

## Preceding form/table verification — 10 December 2026

The owner requested a detailed audit and implementation of UI/form/table upgrades. Presentation changes span nine CSS files, six Razor templates and one lookup JavaScript file. No backend, controller, migration or existing test assertion changed. See the [audit](checkpoint07-form-table-audit.md) and [exact candidate/evidence record](checkpoint07-form-table-verification.json).

- `scripts/build/validate.ps1 -WithoutSql`: zero warnings/errors, 83 Domain + 172 Application + 330 Web tests passed; reports `artifacts/test-results/e17970234b0b404fb00262744ad52548/`.
- `scripts/quality/verify.py --browser`: 27 suites, 1,284 assertions passed. Compiled-preview and isolated SQL suites were not requested in this UI run.
- Rendered audit: 94 cases at 320/390/768/1440px; all 464 checks passed, including reflow, labels, table semantics, lookup selection, invalid forms, desktop scroll/print and approval/return controls.
- Six-role password/TOTP real-app regression: all 123 checks passed, including receipt posting/replay and CSRF rejection. Reconciliation remains clean; the intentional receipt brings the database to 226 movements.

## Preceding seeded/local verification — 10 December 2026

`powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/build/validate.ps1` passed with a fresh allowlisted local SQL test target. SDK 10.0.405 / runtime 10.0.16; application/EF pins and EF tooling updated to 10.0.16 to resolve the restore-blocking Identity vulnerability. Reports: `artifacts/test-results/778975083d9245118e116f1e8b628389/`.

| Gate | Result |
|---|---|
| Locked restore / Release build | PASS — zero warnings/errors |
| Domain / Application / Web | PASS — 83 / 172 / 330, no skips |
| Real SQL Server integration | PASS — all 8 suites, no skips; synthetic fixtures on fresh retained targets |
| Current EF model/snapshot compatibility | PASS — included in Web tests; historical compiled equivalence not claimed |
| Source / utilities / architecture / runner checks | PASS — 23 requested suites; current JSON in `artifacts/quality/local-source-results.json` |
| Dependency vulnerability scan | PASS — 10 projects, no vulnerable packages reported after servicing |
| Development schema / demo data | APPLIED — eight migrations, 31 tables/runtime role; substantial synthetic dataset, clean reconciliation; see latest report |
| Browser / compiled preview | PASS — 28 source/browser/preview suites, 1,383 assertions; includes 106 compiled-preview checks |
| Actual restricted host identity, real sign-in/device/load/recovery/UAT and deployment | NOT ACCEPTED; mandatory gates remain open |

The initial verification table above is retained with its dated commands. The preceding seeded candidate reran the authoritative validator successfully: `artifacts/test-results/ef0d0d5b9d7348f08a6e2ad08a931811/`. Its 23 source suites passed (namespace guard 533 assertions including the development tool); its 123 SQL-backed localhost browser checks covered six actual password/TOTP sign-ins, scoped routes, receipt/replay and CSRF rejection. These checks do not establish restricted pilot identity, physical-device/load/recovery or named UAT acceptance.

Fixes were limited to dashboard namespace/Razor compilation, nullable unit presentation, Windows source/browser-tool compatibility and SQL test fixture configuration/exception/arithmetic expectations. No business state transition or migration-source change was required. The local initializer was exercised on a fresh target and rejects existing databases or a mismatched migration hash. Current evidence does not retroactively change the original manifest.

## Original packaged verification (historical)

Command: `python scripts/quality/verify.py --browser --runtime without-sql`.

| Gate | Result |
|---|---|
| Static UI | PASS — 535 assertions |
| Shared utilities | PASS — 53 assertions |
| Existing standalone browser | PASS — 89 browser + 14 contrast assertions |
| Personnel architecture guard | PASS — 12 assertions |
| Namespace source guard | PASS — 526 assertions |
| Inventory and runner self-tests | PASS |
| Foundation HTTP browser | BLOCKED — local HTTP policy |
| Locked restore/build and offline .NET tests | BLOCKED — SDK and PowerShell absent |
| EF model comparison, new compiled test, SQL, compiled preview, publish, external CI, operational acceptance | NOT RUN |

26 passed, 2 blocked, 0 failed of 28 requested suites. All 703 previously reported assertion names/results remain unchanged. Total 1,229 reported assertions including source guards; no claim of successful compilation or runtime correctness. No production database was contacted.

## Next gate

Complete the restricted Windows runtime identity and serviced SQL/HTTPS configuration, real identity/security workflows, recovery rehearsal, approved source data, device/workload acceptance and named UAT. The owner waived the unavailable baseline builds; do not claim historical equivalence or rewrite migrations for namespace alignment. See the [current report](checkpoint07-local-integration.md) and [host guide](../operations/deployment.md).
