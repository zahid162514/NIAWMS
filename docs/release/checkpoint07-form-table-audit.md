# Form and table design audit — 10 December 2026

The owner requested a detailed UI/form/table audit and implementation of improvements. This is a bounded presentation refinement of the seeded SQL-backed localhost application. The current design contract is [forms and tables](../design-system/forms.md); production release remains NO-GO until the outstanding G/L gates are met.

## Method and coverage

Inspected actual Razor, shared CSS and selector behavior, then used real password/TOTP sessions against the owner-authorized synthetic development database. Baseline: **82 rendered cases** covering 20 routes at 1440, 768, 390 and 320px, plus two invalid submissions. Final audit: **94 cases** covering 23 routes and the same widths, adding the matched physical-return form and department approval queue/decision form. Captured before/after images and measured DOM layout, labels, IDs, table semantics and controls. No password/MFA enrollment screen or session material was captured.

Coverage includes asset/catalog directories and editors, stock balances/movements/receipt/transfer, request directories/drafts, counts/review, custody, maintenance, reporting, accounts/create-account, organization and audit. Final layout interactions use warehouse manager, administrator, employee and department manager; the separate live workflow regression covers all six application roles.

Visible-field checks exclude controls inside closed disclosures. Those controls already had native labels; they are not reported as missing labels. Table/header relationships, original field IDs and description references were inspected independently of the visual changes.

## Findings and implemented corrections

| ID / priority | Observed problem | Implemented result |
|---|---|---|
| FT01 / High | Stock list document width reached **540px at a 390px viewport** and **536px at 320px**. Hidden contextual text inside row links escaped the horizontally scrolling table's containing block. | Relatively position the shared scroll region, retaining the accessible context inside its clipping boundary. Final document widths equal 390/320px; the table still scrolls normally. No page-level overflow mask was added. |
| FT02 / Medium | Narrow request columns split status words and asset identifiers. Action buttons could collapse into extremely tall one-character lines during refinement. | Preserve complete identifier/status/action text, give request identity columns adequate minimum width, and retain horizontal table scrolling. Final seeded request rows measure about **107px on phones**, with intact status labels and readable actions; baseline rows were 121px. Desktop rows intentionally allow larger primary-link hit areas and metadata. |
| FT03 / Medium | Lookup controls repeated the business label in a second gray panel and used implementation-oriented loaded-option wording, adding height to asset/account forms. | Compact the filter, keep a dedicated associated accessible helper label, and use concise counts. Native selection, zero-match recovery, Enter-to-select focus, reset and unchanged submitted fields remain intact. A full-set match does not trigger redundant DOM/status updates. |
| FT04 / Medium | Account creation placed username, password and employee selection in one long desktop column; cancellation was separated from confirmation. | Put username/password in two columns on wider screens, keep employee/roles full width, add clear role hit areas, and group confirm/cancel within the same form. Phones retain one column and full-width actions. |
| FT05 / Medium | Receipt reference/date and issue recipient/reason followed a large advisory stock preview, separating required entry from quantity. | Present all required transaction fields before the estimated balance preview, then the review and confirm actions. Preserve field names, antiforgery/operation identity, required validation and the server-confirmed posting result. |
| FT06 / Medium | Asset help moved ahead of the editor on narrow screens, delaying the first field. Section boundaries and action grouping varied between forms. | Place mobile asset guidance after the editor, use native section legends with restrained bands, strengthen labels/invalid cues, and use consistent action groups. Action footers stay in flow and do not overlay fields. |
| FT07 / Medium | Stock quantities were not consistently right-aligned with their column header; row actions and long lists were harder to scan. | Align stock quantities/headers right, retain units and tabular numerals, use subtle alternating rows, and keep row actions readable. At desktop widths >=1200px, table regions have bounded vertical scrolling with sticky headers. Phones keep document scrolling plus native horizontal table regions. |
| FT08 / Low | Search/filter submission competed visually with primary record creation actions; print behavior needed protection from the new desktop table treatment. | Use secondary search/filter buttons on asset/catalog/stock directories. Print removes table height bounds and sticky positioning and permits wrapping. QR geometry and underlying report/query contracts remain unchanged. |

## Concrete verification

| Check | Actual result / evidence |
|---|---|
| Authoritative locked Release build | PASS, zero warnings/errors; `scripts/build/validate.ps1 -WithoutSql` |
| Domain / Application / Web tests | **83 / 172 / 330 passed**, zero failures/skips; **585 total** |
| Current source + standalone browser runner | **27 suites passed**, 1,284 reported assertions; includes 500-option selector, mobile/short-screen, contrast, recovery and UI acceptance fixtures |
| Rendered form/table audit | **94 cases, 464 checks passed**, no failed checks |
| Reflow at 320/390/768/1440 | All audited pages fit the document viewport; wider table content stays inside its scroll region |
| Native semantics / labels | No duplicate IDs, unlabeled visible controls or broken descriptions; audited table captions and column-header scope retained |
| Native interactions | Selected lookup value and submitted field names preserved; Enter focus, keyboard/column scrolling, sticky desktop headers and print reset pass |
| Approval / return | Rejection still requires a reason and retains operation identity; missing components still require notes; physical receipt stays an explicit unchecked acknowledgement |
| Invalid forms | Real empty asset/account submissions show server validation without creating records |
| Six-role real-app workflow regression | **123 checks passed**, zero failures; includes password/TOTP, permitted/forbidden routes, actual receipt posting/replay and CSRF rejection |
| Post-regression database reconciliation | **Clean**: zero balance, open-custody, checkout or transfer mismatches; 226 movements, 1,001 audit events and 550 receipts. The intentional receipt adds one movement/audit/receipt; all other entity counts stay unchanged |

Runtime reports: `artifacts/test-results/e17970234b0b404fb00262744ad52548/`. Log: `artifacts/quality/ui-form-table-runtime.log`. The eight isolated SQL integration suites were **not rerun for this presentation-only change**; their previous seeded-candidate result remains separate. Current live form posting and reconciliation do not replace full SQL release acceptance.

Final implementation identity: **`a1793810e4d34bcd4250a1be3bb47b9db336d7c95823ef6519ab69c06ee1c4d9`**, covering 472 implementation/configuration files. Exactly 16 source files differ from the preceding seed inventory: nine CSS, six Razor and one JavaScript. Backend, controllers, test assertions and tooling match that inventory; all 17 migration/snapshot files are unchanged. The companion JSON records every affected file's before/after hash and raw evidence hashes. Documentation and ignored audit tooling are outside this implementation identity.

Additional actual commands: `python scripts/quality/verify.py --browser --output artifacts/quality/ui-form-table-browser-final.json`, `python artifacts/quality/ui-form-table-audit.py after-final`, `python scripts/quality/check-development-app.py`, and `dotnet run --project tools/NIAWMS.DevelopmentData -c Release --no-build --no-restore -- --verify --server '.\SQLEXPRESS' --database Niawms_Development`. Python/Node/Edge were provided by the existing local verification environment. The audit script and raw output are retained under ignored `artifacts/quality/`; they are not production code.

Final strict HTTPS GETs to `/Account/Login` and `/health/live` both return 200 without bypassing certificate validation. Process 10324 owns only loopback listeners (`127.0.0.1`/`::1`) on 7243 and 5243. Evidence: `artifacts/quality/ui-form-table-live-host.json`.

The first styling iteration exposed mobile action insets and a redundant lookup status mutation in the existing browser tests. Both were corrected in the implementation, and the unchanged existing browser assertions pass. Table diagnostic checks also caught overly narrow action columns during refinement; the final widths prevent that regression. Intermediate logs are retained separately and are not represented as final passing evidence.

## Visual evidence

Images contain synthetic data only. Full-page captures include the existing fixed/sticky workspace navigation; dedicated desktop action captures show the lower editor regions.

| Screen | Before | Final |
|---|---|---|
| Asset registration, desktop | [Before](../../artifacts/quality/ui-form-table/before/asset-form-1440.png) | [After](../../artifacts/quality/ui-form-table/after-final/asset-form-1440.png) |
| Asset registration, phone | [Before](../../artifacts/quality/ui-form-table/before/asset-form-390.png) | [After](../../artifacts/quality/ui-form-table/after-final/asset-form-390.png) |
| Account creation | [Before](../../artifacts/quality/ui-form-table/before/account-form-1440.png) | [After](../../artifacts/quality/ui-form-table/after-final/account-form-1440.png) |
| Phone stock list | [Before](../../artifacts/quality/ui-form-table/before/stock-balances-390.png) | [After](../../artifacts/quality/ui-form-table/after-final/stock-balances-390.png) |
| Request directory | [Before](../../artifacts/quality/ui-form-table/before/requests-1440.png) | [After](../../artifacts/quality/ui-form-table/after-final/requests-1440.png) |

The complete machine audit, detailed interactions and screenshots are in `artifacts/quality/ui-form-table/before/` and `after-final/`. Source/browser results: `ui-form-table-browser-final.json`. Actual six-role results/log: `development-app-smoke.json` and `ui-form-table-live-smoke.log`; the prior smoke result is preserved as `ui-form-table-development-app-smoke-before.json`. Final source identity and affected-file hashes are in the companion [verification summary](checkpoint07-form-table-verification.json).

## Scope and follow-up

Changes are confined to shared/feature CSS, six Razor presentation templates and lookup label/status copy. No controller, Application/Domain/Infrastructure source, migration, public contract, sorting/paging query, authorization or business state transition changed. Verify the exact affected-file list and hashes in the machine record. The app remains available at **https://localhost:7243**, using the existing temporary owner-authorized localhost-only operator identity and synthetic dataset.

Manual screen-reader evaluation, real phone/keyboard hardware, physical print/QR review and complete WCAG acceptance remain required; automated checks are not certification. A wider table intentionally needs horizontal scrolling on phones. Restricted pilot identity, SQL servicing, recovery/load/real data and named UAT remain separate release gates. Further business filtering/sorting or inline editing would require its own scope and application-contract work.
