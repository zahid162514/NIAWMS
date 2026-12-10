# Current implementation status

**Revision 7 checkpoint 07: UI upgrade verified with a Release build, 585 offline tests and real-app browser checks; deployment NO-GO.**

Source publication: the owner requested a new GitHub repository. The private [zahid162514/NIAWMS repository](https://github.com/zahid162514/NIAWMS) now contains the reviewed project on `main`; initial source commit `9fec8d7e394cf03e4ebaa5fbe29f878e39ea7eb7`. Generated output, local databases, credential vaults, logs, archives and editor/cache files are excluded. GitHub Actions was in progress at publication; hosted success is not yet claimed. This source upload does not change deployment acceptance.

Latest work: [softer sign-in and shared forms](release/checkpoint07-soft-forms.md) and [current machine record](release/checkpoint07-soft-forms-verification.json). Four CSS files replace outlined input boxes with rounded filled fields, remove the enclosing sign-in card outline, integrate the password toggle and simplify section/action/role boxes. Current locked Release build has zero warnings/errors; all 585 offline tests, 27 source/browser suites (1,284 assertions), 69 public sign-in/reset checks and 464 operational-layout checks across 94 rendered cases pass. Exact candidate identity is in the current machine record. C#, Razor, JavaScript, migrations and existing test assertions are unchanged for this refinement.

The preceding [form/table audit](release/checkpoint07-form-table-audit.md) fixed mobile stock-page overflow, identifier/status wrapping, form hierarchy, account creation layout, action grouping and quantity alignment, and added bounded desktop tables with sticky headers/print resets. Its 94-case/464-check UI and 123-check workflow evidence is retained separately. The eight SQL integration suites passed on the earlier seeded candidate; isolated SQL and six-role stock posting were not rerun for the CSS refinement.

The real application runs on localhost with SQL-backed password/MFA authentication; see the [local demo/sign-in guide](operations/local-demo.md). `Niawms_Development` now contains 240 assets, 48 synthetic employees, 17 generated-password/MFA accounts, 226 movements and 84 requests; all four reconciliation checks are clean after the latest test receipt. The owner authorized a temporary current-Windows-operator identity exception for this synthetic localhost demo only. The [seeded application report](release/checkpoint07-seeded-app.md) and [initial local integration report](release/checkpoint07-local-integration.md) retain their prior candidate results. Historical equivalence, restricted pilot runtime identity, SQL servicing and operational acceptance remain outstanding.

- Baseline: original Revision 6 R12 ZIP, unchanged; its SHA-256 is in the migration manifest (archived: `docs/release/revision7-migration.json`).
- Checkpoint 01 source moves: Requests/Custody in Domain, Application, Infrastructure; feature and component presentation files in Web. Namespaces and source bytes preserved. No new migration, business logic, schema or dependency change.
- The tool manifest is in `.config/`; historical records are isolated. Feature and UI design documents are grouped by subject; historical examples remain explicitly non-executable.
- Original static verification was rerun. Current results and blockers: [Revision 7 acceptance](release/revision7-acceptance.md).
- Checkpoint 02: split 10 mixed-responsibility files into 71 focused files, with original declarations and bodies reconstructed exactly; added offline CI configuration. Namespace and interface migration remain pending.
- Checkpoint 03: 34 assets moved with exact byte preservation; 27 verification files renamed; two historical records externalized. U01 HTTP fixture and .NET runtime gates blocked; 25 suites passed.
- Checkpoint 04: feature/UI consolidation, external history, operational script grouping. Review the document map for any unique obligations in archived scheduling/handoff sections.
- Checkpoint 05: removed ten unreferenced CSS class names, three unconsumed tokens and nine unused Python imports. No C# or JavaScript code deleted. See [cleanup register](release/dead-code-cleanup.md).
- Checkpoint 06: implemented the [people-directory change](release/revision7-people-directory-plan.md) at the owner's request. Three consumers narrowed, lookup implementation unchanged. Its historical archive is unavailable; current Checkpoint 07 DI/application tests pass.
- Checkpoint 07: aligned 49 declaration files and 114 types in Application, Infrastructure and Web. RequestPerson belongs to Application.Organization; five persisted Domain entity files retain their legacy namespace. Current Release build, namespace guard, EF metadata test and SQL suites pass after bounded build/test fixes and .NET 10 servicing. All 17 migration/snapshot source files remain unchanged. See [namespace ownership](architecture/namespace-ownership.md).
- Next: review the softer sign-in and shared fields in the running localhost demo, including manual keyboard/screen-reader, actual phone and physical print checks; use the private account viewer to sign in. Before a real pilot, provision a restricted runtime identity, service SQL Express, create real approved accounts separately from synthetic fixtures, and complete recovery, approved-data/device/workload and named UAT gates. See the current softer-forms report for actual commands and limits.

## Open organizational decisions

| ID | Decision | Due | State |
|---|---|---|---|
| O01 | Pilot site, workflow owner and one-asset-per-request scope | Day 01 | Proposed; owner confirmation needed |
| O02 | Six-role assignments, approvers and independent adjustment reviewer | Days 01–05 | Proposed; names not supplied |
| O03 | Supported SQL engine/staging hosting, budget, data location, DNS/TLS and access | Before pilot | This PC selected; local SQL Server 2022 Express RTM verified and fresh development/test databases authorized. Restricted runtime identity, SQL patching and trusted pilot HTTPS/network setup remain open |
| O04 | Asset tags, fixed stock units, verified employee/asset/opening-stock data | Day 03 | Not supplied |
| O05 | Retention, RPO/RTO, backup destination and support owner | Day 08 | Proposed defaults only |
| O06 | Exact release candidate, users and pilot launch timing | Day 10 | Not ready for decision |

These open decisions do not prevent documentation or synthetic local implementation. They block only work that actually depends on their answer, and real operational launch where relevant.

## Update rule

Record candidate hash, commands, actual results, affected files and next work in the current checkpoint report. Unavailable prerequisites remain BLOCKED. Never promote historical PASS results into current acceptance.
