# Revision 5 — U17 global validation, feedback and recovery

## Implementation contract

- Server-rendered validation summaries link only to the field keys explicitly declared by the current editor. The prefix remains scoped to the original action. Unmapped keys (including technical and domain-level errors) render as text, not broken anchors. The error summary never renders exceptions. The existing field-error markup, native constraints and server ModelState remain authoritative. The request detail page retains its already action-aware mapping.
- Shared `site.js` opens containing disclosures and focuses visible linked inputs. Invalid or hidden targets are not followed. Focus on initial render selects the first visible nonempty summary. Existing authentication method switching continues to handle its own inputs.
- All native POST forms keep the U01 duplicate-submit guard and live status. After eight seconds the message changes to waiting guidance, not an error. The timer never unlocks the form or starts a retry. Browser history restoration and canceled submissions clear the timer and pending state. No named submitter, hidden key, credential or version is disabled or changed by this enhancement.
- `_EmptyMessage` presents first-use, filtered and completed-queue states across assets, requests, reports, counts, adjustments, stock balances, stock movements, approved handovers and custody. The calling views retain authorization-sensitive links and filter context. Other modules retain their existing context-specific empty states. No synthetic counts or creation rights are added.
- `_UnconfirmedNotice` is shared by the six retry views. Existing retry form actions, hidden fields, operation keys and versions are unchanged. Explicitly rejected stock submissions retain their separate error branch. The generic error screen warns against repeating potentially committed operations and shows a request reference.
- `feedback.css` applies shared token-based presentation, accessible focus spacing, pending and empty-state styling, print exclusions and recovery notices. Existing receipt and asynchronous search/preview feedback remains intact. No blanket skeletons or optimistic inventory mutations; existing MVC pages use native navigation.

## Acceptance and scope

U17 is implemented in source. Static/mock and standalone Chromium fixture evidence is in `docs/evidence/ui/ui-v5-u17.md`. No new production dependencies, database migrations, seed data, controller or business-layer changes. Full .NET/Razor compilation and SQL/device acceptance remain pending. U18 is the next package, and must include actual MVC/accessibility/performance verification where an environment is available.
