# Revision 5 U08 — Searchable entity selectors and request draft preservation

## Current refinement — 10 December 2026

The owner-requested [form/table audit](../release/checkpoint07-form-table-audit.md) simplifies loaded-choice filtering: compact search, an associated visually hidden helper label, concise choice counts and unchanged native select/field submission. Selected values remain pinned through zero-match filters and Enter still focuses the select. Filtering to the same complete option set preserves both DOM options and live status without redundant mutation. The 500-option browser regression remains binding. Original source-stage notes below are historical; use the current audit for executed results.

Status: source implementation, static and mocked interaction verification complete; MVC compilation, live browser and SQL acceptance pending.

## Scope and UX contract

The request editor previously used a separate GET form for search, which reconstructed the draft input on each search or page change. The replacement keeps the original request fields in a single POST form. Search and pagination update only the equipment results; selected equipment is retained even outside the current result page. The existing Save draft & review operation remains the only draft mutation. Review, submission, approval, cancellation, custody and return policies are unchanged.

- `RequestsController.AssetOptions`: GET `/requests/asset-options?term=...&page=...` returns only eligible equipment IDs, labels, make/model, total and page metadata from `IRequestService.AssetsAsync`. Service permissions and MFA remain authoritative; no-store response, no write and no draft fields in the search URL. Existing 25-record pagination and service bounds remain in force.
- `RequestsController.SearchDraft`: CSRF-protected POST `/requests/search-draft` supports native search and pagination if JavaScript is unavailable. It accepts the original editor fields, checks edit permission for an existing draft and renders the editor without writing, changing the version or generating an operation key. Incomplete editor fields are permitted for search only. A recoverable database/timeout failure redisplays the original fields with a 503 status. Session/authorization failures remain handled by existing security filters.
- `request-editor.js`: 250ms debounced search, immediate explicit search, cancellation and response-generation guards, accessible loading/status/empty/error feedback and focus recovery. Native radio selection remains authoritative in the form; results are created with text nodes. Existing selection, purpose, dates, ID, version and operation key are not discarded. A dirty-form navigation warning is best effort and browser-controlled; a confirmed form submission does not trigger it. No browser storage or autosave of unsaved request data is introduced. The duration preview uses explicit Dhaka offset and is advisory.
- `entity-picker.js`: progressive filtering of the existing native select controls in eight views (asset registration, catalog editor, stock posting, stock review, custody return, account creation, employee editor, warehouse setup). Search is shown for selects with at least eight options including placeholder, preserves the selected option and original submitted field, exposes counts and zero-match recovery, and does not submit a new field. Existing native labels, validation, disabled options and server validation remain. No JS is required for these selects.
- `entity-picker.css`: token-based responsive editor, native radio options, focus, status and loaded-option filtering.

## Boundaries and decisions

Only the equipment request search is full-dataset server-paginated in U08. Other entity filters deliberately search only already-loaded lookups (existing limits, usually 500), rather than introducing new application query contracts or silently claiming complete search. No change to Application/Domain/Infrastructure, schema, seed data, authentication policy, operation identity, concurrency or approval rules. Native fallback is a full page POST and does not save a draft; browser network/session failures cannot guarantee draft recovery with JS disabled. No automatic resume after closing the page. No new production dependencies or frontend framework.

## Runtime acceptance cases (pending)

1. Enter purpose and dates, search repeatedly, page results, select a new asset, confirm all other fields stay unchanged, and save/review using the original operation key.
2. Repeat with JS disabled, including a partial/incomplete draft; confirm no request rows are created by search and the final save validates normally.
3. Verify auditor denial, MFA requirements and draft ownership; test changed record state, stale version and an asset becoming ineligible between selection and save.
4. Use slow and out-of-order responses, empty results, failed requests and expired sessions; ensure the draft remains on screen and status is announced.
5. Test loaded-option filtering with a selected option outside results, keyboard and screen-reader access, form reset, browser back, long labels, IME text entry and narrow viewport.
6. Validate duration, browser-specific unsaved-change warning, native forms, CSRF, no-store and unchanged existing workflows.

Next: U09 — Approvals and request lifecycle.
