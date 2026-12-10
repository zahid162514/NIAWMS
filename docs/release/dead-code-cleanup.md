# Checkpoint 05 — dead-code disposition register

Scope: bounded static cleanup, not proof of complete dead-code absence. Baseline: unchanged Checkpoint 04 ZIP. Original changed files and retired checkpoint evidence are in `NIAWMS_Revision7_Checkpoint05_CleanupEvidence.zip`; hashes in the [manifest](checkpoint05-cleanup-manifest.json). The original source ZIP is also a rollback point.

## Removed

| ID | Class/token | Location and reason |
|---|---|---|
| CSS01 | `.tag-lookup` | layouts/pages.css; obsolete lookup block and responsive overrides, no literal consumer |
| CSS02 | `.register-footer` | layouts/pages.css; old footer and responsive overrides, no literal consumer |
| CSS03 | `.report-table-wrap` | features/stock.css; no literal consumer; active table wrappers retained |
| CSS04 | `.date-cell` | core/foundation.css; no literal consumer; time and quantity branches retained |
| CSS05 | `.asset-code` | core/foundation.css; no literal consumer; tag and catalog-code branches retained |
| CSS06 | `.form-stack` | components/identity.css, layouts/mobile.css; no literal consumer; identity-form and field-grid branches retained |
| CSS07 | `.recovery-option` | components/identity.css; no literal consumer; secret-panel preserved |
| CSS08 | `.admin-grid` | components/identity.css; no literal consumer |
| CSS09 | `.admin-stack` | components/identity.css; no literal consumer; admin-help retained |
| CSS10 | `.admin-error` | components/identity.css; no literal consumer; admin-card rules retained |
| TOK01–03 | `--inverse-muted`, `--inverse-border`, `--space-10` | core/foundation.css; defined but not consumed by source, tests or tooling |
| PY01 | base64, os, shutil | ui-acceptance.browser.py; no AST name loads |
| PY02 | shutil | design-foundations.browser.py; no AST name loads |
| PY03 | os, shutil, re | transaction-recovery.browser.py; no AST name loads |
| PY04 | os, shutil | responsive-layout.browser.py; no AST name loads |

All ten CSS classes had no exact token reference outside CSS across 421 text source/test/tool files in the baseline. Dynamic class producers were inspected (Razor expressions, JavaScript DOM changes). Mixed selector lists were pruned, not deleted wholesale. This is repository-local evidence; external markup consumers or untested compiled states remain a risk. No CSS asset file or browser test was deleted.

The previous checkpoint's integrity checker and verification report are archived, not considered unused production code. The replacement checkpoint gate checks the protected source inventory, reviewed cleanup hashes, retired references and documentation links. It is temporary and must be superseded by sustainable regression checks for later source changes.

## Retained / not proven dead

| Candidate | Reason |
|---|---|
| `ops-metric--danger`, `--warning`, `--action` variants | `_DashboardMetric.cshtml` constructs the class from a tone |
| `is-current` | Requests/Details.cshtml constructs `is-@step.Kind` |
| `review-step--current`, `review-step--complete` | StockReview/_ReviewLifecycle.cshtml constructs `review-step--@step.Tone` |
| `mobile-nav--3` | Shared/_Layout.cshtml constructs the class from navigation count |
| `input-validation-error` | MVC can generate validation classes |
| `.badge` | Generic reusable design selector, retained pending design-contract review |
| `WebPresentation`, `ReadPaging` | Extension methods are called without class names |
| Controller classes, EF entities/migrations, Razor partials and DI services | Framework discovery, mapping and dynamic references; name count is not a proof of disuse |
| C# private members and locals | Lexical candidate scan did not establish safe deletions; .NET compiler absent |
| JavaScript variables and functions | Textual scan and TypeScript unused-symbol diagnostic filter did not identify a confirmed candidate; this was not a successful type check |
| All static assets and Razor files | Retained; no file-level removal justified by the current evidence |

## Next verification

Run the locked build, offline tests, compiled PreviewHost, actual MVC UI and isolated SQL gates. Use compiler/Roslyn and framework-aware review for C# candidates, and rendered state coverage for CSS. Do not treat this bounded cleanup as proof that no dead code remains. Do not remove public contracts, security controls, migrations, or tests merely because static name searches miss them.
