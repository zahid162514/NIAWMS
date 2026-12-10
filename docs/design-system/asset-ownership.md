# Frontend asset ownership

Assets are under `src/NIAWMS.Web/wwwroot/`. No bundler is required. Checkpoint 03 moved the files without changing bytes; checkpoint 05 removed only reviewed unused CSS selectors and tokens (see [cleanup register](../release/dead-code-cleanup.md)). The public paths are unchanged since checkpoint 03. The shared `_PageHead.cshtml` retains existing conditional loading, cascade, script order, deferred execution and versioning. Do not introduce duplicate aliases or reorder styles during mechanical cleanup. Confirm compiled delivery and external consumers before deployment.

| Group | Responsibility |
|---|---|
| core | Global foundation and shared interaction behavior |
| layouts | Authentication/workspace shell and mobile behavior |
| components | Shared controls, navigation-related interactions, feedback and identity styling |
| features | Business-specific interactions and styles |

## Path mapping

| Previous path | Current path |
|---|---|
| `css/foundation.css` | `css/core/foundation.css` |
| `css/pages.css` | `css/layouts/pages.css` |
| `css/mobile.css` | `css/layouts/mobile.css` |
| `css/auth.css` | `css/layouts/auth.css` |
| `css/directory.css` | `css/components/directory.css` |
| `css/entity-picker.css` | `css/components/entity-picker.css` |
| `css/feedback.css` | `css/components/feedback.css` |
| `css/identity.css` | `css/components/identity.css` |
| `css/administration.css` | `css/features/administration.css` |
| `css/assets.css` | `css/features/assets.css` |
| `css/custody.css` | `css/features/custody.css` |
| `css/dashboard.css` | `css/features/dashboard.css` |
| `css/maintenance.css` | `css/features/maintenance.css` |
| `css/reporting.css` | `css/features/reporting.css` |
| `css/requests.css` | `css/features/requests.css` |
| `css/stock-review.css` | `css/features/stock-review.css` |
| `css/stock-transactions.css` | `css/features/stock-transactions.css` |
| `css/stock.css` | `css/features/stock.css` |
| `js/site.js` | `js/core/site.js` |
| `js/form-state.js` | `js/core/form-state.js` |
| `js/interaction-utils.js` | `js/core/interaction-utils.js` |
| `js/mobile-workspace.js` | `js/layouts/mobile-workspace.js` |
| `js/workspace-navigation.js` | `js/layouts/workspace-navigation.js` |
| `js/entity-picker.js` | `js/components/entity-picker.js` |
| `js/tag-scanner.js` | `js/components/tag-scanner.js` |
| `js/assets.js` | `js/features/assets.js` |
| `js/auth.js` | `js/features/auth.js` |
| `js/catalog-setup.js` | `js/features/catalog-setup.js` |
| `js/custody-inspection.js` | `js/features/custody-inspection.js` |
| `js/maintenance.js` | `js/features/maintenance.js` |
| `js/request-decision.js` | `js/features/request-decision.js` |
| `js/request-editor.js` | `js/features/request-editor.js` |
| `js/stock-review.js` | `js/features/stock-review.js` |
| `js/stock-transactions.js` | `js/features/stock-transactions.js` |

## Verification mapping

All milestone IDs remain traceable; descriptive filenames replace chronological names. Run `python scripts/quality/verify.py --browser` from the root. See the manifest (archived: `docs/release/revision7-checkpoint03-manifest.json`) for the exact old-to-new suite and fixture mapping.
