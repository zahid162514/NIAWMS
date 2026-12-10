# Forms and tables — current presentation contract

Owner-requested audit and upgrade, 10 December 2026. Use with [foundations](foundations.md), [data tables](data-tables.md), [entity pickers](entity-pickers.md) and the [current audit/evidence](../release/checkpoint07-form-table-audit.md). This changes presentation within existing workflows; application authorization, validation, payloads and transaction boundaries remain authoritative.

## Form structure

Keep a clear page title, a short purpose, then the editable fields. Native fieldsets/legends group asset identity, equipment details and storage/condition; a simple heading/divider separates them without adding another enclosing box. Labels use the shared semibold weight; field help and errors retain separate type/color roles. Input text stays 16px, controls at least 44px and phone action targets 48px.

The owner requested softer inputs and sign-in presentation after the initial audit. Shared native text/date/number/password/search inputs, selects and textareas now use a pale filled surface (`--field-surface`), 12px field corners and a contrast-bearing bottom edge. Hover strengthens the bottom edge; keyboard focus keeps the existing two-pixel outline and changes to a white field surface. Invalid fields retain red boundaries/messages; disabled/read-only states remain distinct. Forced colors restores full system-color boundaries. Checkboxes and radios retain their native shape and behavior. See the [refinement evidence](../release/checkpoint07-soft-forms.md).

Authentication uses an open borderless form on a white canvas, an inset rounded brand panel and 52px fields. The existing Show/Hide password button sits inside the password field, with reserved text space and a 44px target. Without JavaScript the button stays hidden and the field uses its full width. Password/reset/MFA form names, autocomplete, validation, antiforgery and secret handling remain unchanged.

Show the fields required to complete a task before advisory previews. Stock receipt quantity/reference/date and issue recipient/reason precede estimated balance changes. Previews remain explicitly estimated; saved server results establish completion. On small screens, asset guidance follows the editor. Do not hide business instructions required to make the decision.

Account creation uses two columns for username/password on wider screens and one on phones; employee selection and roles span the editor. Role labels have clear hit areas and checked/focus states. Original account fields, independent role authority and private-password handling are preserved.

Group confirm and cancel actions together. Footers use a simple top divider and open spacing; phone actions use the full available width with no horizontal inset. Form buttons use the same 12px corner family as the fields. Action rows remain in document flow, so they do not cover fields, validation or the mobile navigation. Submitter names, operation keys, rowversion fields and antiforgery tokens must remain in the same native form. A cancel link retains its GET navigation behavior.

## Lookup controls

Keep the visible business field label attached to its native select. The optional search input has its own associated accessible label, `Filter choices for <field>`, visually hidden to avoid a second visible business label. Counts use short wording about the shown choices, without suggesting a new full-dataset search.

The helper input has no submitted name. Preserve the selected option when it does not match the current filter; show its retained-selection notice and a useful zero-result recovery. Enter focuses the native select. Reset, browser back and no-JavaScript fallback retain the native behavior. A query that matches the same full set should not replace options or rewrite the unchanged live status.

## Tables

Use native table/caption/header/cell semantics at every width. Headers stay readable and status/identifier words are not split into tiny fragments. Long descriptive text can wrap normally; read-only identifiers, status chips and action buttons have suitable intrinsic widths. Request identity columns have a 14rem minimum and action buttons cannot collapse to one-character lines. Wider tables use their labeled horizontal scroll region, not page-wide overflow.

The scroll region is positioned relatively so absolutely positioned screen-reader context stays inside its clipping/scrolling boundary. It remains focusable and supports native keyboard scrolling and the existing named column-scroll buttons. Do not remove hidden contextual text or mask the document with `overflow-x:hidden` to conceal a sizing defect.

At desktop widths of at least 1200px, directories have a vertical bound of `min(62vh,42rem)` and sticky column headers. Phone tables keep ordinary document scrolling and contained horizontal scrolling. Pagination remains outside the table region and uses actual server result counts and explicit filter maps. No current-page-only sorting/search is introduced.

Use subtle alternating rows, restrained hover/focus-within treatment and existing semantic colors. Align stock quantities and their headers right, retain tabular numerals and show each fixed unit; do not sum unrelated units. Keep authorized actions distinct and readable.

## Validation, print and verification

Invalid fields retain their messages and `aria-invalid`, with a soft error surface and label emphasis as additional cues. Summaries keep linked field navigation and focus behavior. Check duplicate IDs, accessible labels/descriptions, selected values and native required behavior after any layout change.

Printing removes table height bounds and sticky positioning, allows readable wrapping and preserves native rows/headers. QR geometry and protected authentication material retain their existing separate contracts. Test desktop/tablet/390/320px, keyboard scroll/focus, empty/error states, real roles, no lost submitted fields and physical print/accessibility acceptance separately. Automated results are evidence for their stated scope, not WCAG or launch certification.
