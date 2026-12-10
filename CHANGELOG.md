# Changelog

## Checkpoint 07 softer sign-in and inputs — 10 December 2026 (unreleased)

- Replaced outlined input boxes with rounded filled fields, simplified section/action/role boxes, and opened the sign-in layout with an inset brand panel and integrated password toggle.
- Preserved labels, native controls, focus/invalid/disabled states, forced colors, reduced motion and credential handling. Changes are limited to four CSS files.
- Locked Release build, 585 offline tests, 27 source/browser suites and 69 focused public-form checks pass. See the softer-forms report for current operational-layout evidence and screenshots; SQL/posting tests were not rerun for this refinement.

## Checkpoint 07 form/table upgrades — 10 December 2026 (unreleased)

- Audited seeded real pages at four viewport widths; fixed mobile stock overflow and split identifiers/statuses, aligned quantities, and added bounded desktop table scrolling with sticky headers and print resets.
- Improved form sections, invalid cues, lookup presentation, mobile guidance order, account creation columns/role targets, action grouping and transaction field order. Backend, migrations and existing test assertions are unchanged.
- Locked Release build and 585 offline tests pass. All 27 source/browser suites, 464 checks across 94 rendered cases, and 123 six-role live workflow checks pass; database reconciliation is clean. Eight isolated SQL suites were not rerun for this UI change. See the detailed audit and current verification summary.

## Checkpoint 07 seeded local application — 10 December 2026 (unreleased)

- Added a guarded non-shipping development data console tool: 240 assets, 48 employees, 17 individually generated password/TOTP accounts, and representative stock/request/custody/service history through actual application services. Replay preserves counts and reconciliation is clean.
- Added localhost start/stop scripts and a private interactive DPAPI-backed credential viewer. The owner authorized temporary current-Windows-operator use for synthetic localhost testing only.
- Reran the locked Release build and all 593 .NET tests. The running real app passes 123 browser checks across six password/MFA identities, scoped pages, receipt/replay and CSRF rejection. Pilot release gates remain open.

## Checkpoint 07 local integration — 10 December 2026 (unreleased)

- Updated SDK/ASP.NET Core/EF pins to serviced .NET 10 versions and regenerated dependency locks; fixed dashboard/Razor compilation and nullable unit presentation.
- Corrected SQL fixture configuration, EF exception assertions and count arithmetic; current locked Release build and all 593 .NET tests pass, including eight SQL suites.
- Corrected Windows path/UTF-8 verification tooling; all 28 source/browser/compiled-preview suites pass. Existing migration/snapshot source remains unchanged.
- Initialized fresh local development/test SQL databases, added explicit-target/hash-checked initialization, database and operational guides, and current evidence. Owner waived unavailable historical baseline builds and selected this PC. Pilot/runtime identity, security/recovery/device/UAT gates remain open; no deployment.

## Revision 7 — Checkpoint 07 (uncompiled candidate)

- Aligned 49 declaration files and 114 types across Application, Infrastructure and Web; migrated consumers, tests, preview composition and Razor imports.
- Moved RequestPerson to Application.Organization. Preserved all five persisted Domain entity namespace identities and every migration file.
- Added source namespace guard and an unrun EF model compatibility test. Existing verification assertions preserved; compile and runtime gates remain blocked.

## Revision 7 — Checkpoint 06 (uncompiled candidate)

- Introduced `IPeopleDirectory`, narrowed Maintenance, Reporting and Import dependencies, and retained `IRequestStore` inheritance for workflow compatibility.
- Registered aliases to the existing scoped SQL store and singleton synthetic workspace. Existing SQL and synthetic lookup code is unchanged.
- Added application, DI and isolated SQL regression tests; replaced the temporary source-freeze runner gate with a focused source architecture guard. Compiled verification is blocked.

## Revision 7 — Checkpoint 05

- Retired ten unreferenced CSS classes and three unconsumed design tokens; preserved surviving rules and their order. Removed nine unused Python imports from four browser tests.
- Preserved all C#, Razor, JavaScript, migrations, dependency locks and test assertions. Archived the superseded temporary checkpoint checker and report.
- Compiler-aware C# cleanup and compiled runtime acceptance remain pending.

## Revision 7 — Checkpoint 04

- Consolidated feature-specific UI and business references; externalized historical records with exact archive hashes.
- Grouped build, development, database and release scripts; updated CI, runner and SQL test-project path references.
- Retired the obsolete diagram renderer (deleted input directory); retained original in the companion archive.
- No production code, SQL permission statements, migration or frontend assets changed.

## Revision 7 checkpoint 03 — frontend and tooling cleanup (unreleased)

- Moved 34 static assets into responsibility-based folders; preserved asset bytes and load order. Updated local URL references, fixtures and two .NET test expectations. Old flat asset URLs retired.
- Renamed 27 verification scripts/fixtures by subject; restored U01 fixture to the browser runner.
- Externalized historical baseline and empty evidence with SHA-256 traceability.
- 25 suites passed, 2 blocked (HTTP fixture and .NET runtime). No production deployment.

## Revision 7 checkpoint 02 — focused source ownership (unreleased)

- Split ten mixed-responsibility C# files into 71 focused files, preserving declarations, implementations and namespaces.
- Placed shared application and infrastructure contracts/services under physical Common and Organization ownership; extracted ReportingQueries from contracts.
- Added source-reconstruction verification, pinned development tools and offline GitHub Actions configuration.
- Interface segregation, compiled tests, SQL and release acceptance remain blocked or unrun.

## Revision 7 checkpoint 01 — mechanical restructuring (unreleased)

- Split physical Requests/Custody directories across Domain, Application and Infrastructure; organized Web presentation files by feature or shared component.
- Preserved production source, test and PreviewHost bytes; no namespace, business behavior, schema or package changes.
- Moved .NET local tool manifest to `.config/`.
- Moved day and UI contracts into subject-oriented directories; isolated historical plans, diagrams and evidence. Repaired relative Markdown links.
- Updated path-based UI verification without dropping its assertions; replaced the historical frozen-source checker with a checkpoint-specific byte-preservation gate. The old checker is retained in the unchanged original ZIP.
- Added contributor conventions and the current release roadmap. Runtime acceptance remains blocked pending .NET/PowerShell and isolated SQL.
