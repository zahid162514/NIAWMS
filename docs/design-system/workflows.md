# NIAWMS UX specification — inventory workspace

Shared UX requirements. Historical revision details remain in the companion archive. See [current status](../IMPLEMENTATION_STATUS.md) for implementation and acceptance; do not infer current test results from historical references.

Typography refinement: Inter Variable v4.1 is the self-hosted runtime family, with exact roles, numeric/identifier behavior, loaded/blocked font checks and short-screen rules in the refinement contract (historical reference excluded). Actual font/package/browser evidence is recorded in the V4 implementation handoff.

## 1. User goals and priority

| Actor | Question to answer first | Priority journey |
|---|---|---|
| Warehouse operator | Which record needs receiving, handover or return? | Existing scoped queue/Find tag -> detail -> explicit command -> receipt |
| Warehouse manager | What is overdue, held or awaiting independent review? | Attention/review list -> authorized record -> permitted decision |
| Employee | What is the state of my request, and what must I return? | Own requests/custody -> detail -> next permitted action |
| Department manager | What requires my department's decision? | Pending queue excluding self -> submitted detail -> approve/reject |
| Auditor | Can I trace this asset or quantity through history? | Authorized register/balance -> immutable history |
| Administrator only | Who needs account/access/organization maintenance? | Managed accounts/organization/security audit, no business metrics |

A user should identify the current module, main record/state and next permitted action before reading explanatory copy. Empty state must offer a relevant authorized step, not fabricate values or encourage account self-registration. The neutral design reduces decorative competition; it must not reduce the visibility of a dangerous or exceptional state.

## 2. Navigation and mobile behavior

Desktop >=1200px: 224–232px charcoal sidebar, 64px white header, 24px content gutter, 20–24px gaps. Navigation has short groups and consistent local icons. One Dashboard destination replaces competing Overview and Reports & overview labels for business roles. Account/security prerequisites remain resolved through Home before any business landing redirect/link. Administrator-only gets an access workspace instead.

Assets, Catalog and Quantity stock remain different destinations. Custody/returns, requests and maintenance stay operational journeys; a visual sidebar group never grants role permission. Hide empty/unauthorized groups. The count/state in a navigation label must come from a real existing permitted query or be omitted.

The header shows real page/account context. Do not show a nonfunctional search, bell, message dot, theme switcher or upgrade card to match the reference. Search sits inside its own module table. Global search and notification models are outside this change.

Tablet 768–1199px uses the existing native navigation disclosure and two-card grids. Mobile <768px retains Home / Find tag / More, with Home / Accounts / More for administrator-only. One menu list, no duplicate hamburger. Auth pages have neither operational navigation nor bottom bar.

Keep bottom safe-area space and control scroll margins so focused inputs/actions remain visible. Preserve native links/disclosures and a useful JS-disabled experience. Avoid an inner scroll region on a small form; permit natural document/content scrolling. Sticky actions are optional only after proving they do not obscure fields, errors, last row or mobile keyboard.

### Mobile filter sequence

1. Page title/count and relevant primary action.
2. Module search field and Search action.
3. Filters disclosure with currently applied count/summary; selected values remain available when reopened.
4. Actual applied criteria and Clear filters.
5. First matching record, not an oversized summary/toolbar stack.

Dates for audit/movements can live inside the disclosure, but the current range must remain visible and state that the end date is exclusive. GET parameters hold supported filter/page/sort state. Opening/closing filters is not a new saved-view feature.

Proposed target: at 390×844 in an unfiltered short-name synthetic fixture, title/search/first record should fit within the first useful viewport. Record the synthetic notice separately; long error messages, opened filters and long names legitimately expand. This is a design target, not a measured current result.

## 3. Dashboard contract

### Layout and progressive delivery

Keep existing Day08 summary/query definitions. Four cards maximum: label, prominent number and unit, small supported icon, clear matching drilldown. At most one charcoal featured card; other cards white. Do not repeat arrows/icons in every corner. Tablet has two columns; mobile one.

Below cards, put a meaningful permitted worklist next to a narrow context/action surface. Fetch only from existing authorized application queries and bound the displayed rows. Web composition may call services; Razor must not query stores. If a panel needs a new use case, ship a compact real navigation/task list and defer the data panel explicitly.

| Role | Existing four-card set | Valid supporting content |
|---|---|---|
| Warehouse roles | Approved requests; open custody; overdue; service attention | Existing approved list/custody/service detail links and permitted receive/issue/lookup tasks |
| Employee | Available equipment; own open custody; own overdue; own requests | Own request/custody rows, Find tag, allowed availability list |
| Department manager | Actionable pending decisions excluding self; department/own custody; overdue; own requests | Current department approval queue and authorized assignment context |
| Auditor | Available assets; active assets; authorized open custody; overdue | Read-only register/stock/history/audit navigation |
| Admin alone | No business cards | Accounts/organization/security tasks already authorized |

An approval counter includes Approved requests according to the existing query; it is informational. It is not an eligible-now handover promise or reservation. Do not call it Ready without a new matching eligibility contract.

### Existing metric meanings

| Measure | Definition / exclusions |
|---|---|
| Available equipment | Active serialized asset, active item/category, Good/Fair condition, InService, no open custody/fault; matching scoped list |
| Open custody | Authorized custody without recorded return, including equipment under service hold |
| Overdue | Open custody with due strictly before the server as-of time; equality is not overdue |
| Pending decisions | Submitted requests the current department manager can review, excluding own request and other department |
| Service attention | Active asset outside InService or with unresolved fault; can include Lost/Retired; independent of custody |
| Recorded stock pairs | Existing item/bin balance records, not fabricated zero pairs or quantities summed across units |
| Active zero pairs | Existing quantity item/category/bin/warehouse active pair with balance zero |
| Active assets | Active asset records in allowed register scope; archive excluded |

Department scope for assignments is **DepartmentIdAtIssue**, confirmed by the owner; request history uses DepartmentIdAtSubmission. Current actor's active employee/department is reloaded from the server. Scope applies before count/materialization, not after rendering.

### Time, charts and reconciliation

Display the actual server as-of time in Dhaka. A current-state card does not change because an unrelated activity date filter changed. Dated movement/audit/history uses [from,to) instants derived from Dhaka midnight and retains the existing bounded range.

No revenue/value, picking accuracy, turnover, shipments, route maps, capacity gauges, AI restock or comparison percentages are introduced. Charts in the reference supply composition inspiration, not new business scope. The absence of a chart is preferable to a fictional measure.

Stable-fixture summary and drilldown counts agree. Separate live HTTP requests may legitimately see newer records; do not promise a shared snapshot across clicks. A query failure is unavailable with retry navigation; a successful empty query shows zero. The consistency checkpoint remains read-only and real SQL acceptance remains mandatory.

## 4. Record and detail hierarchy

A list row should distinguish identity, secondary context, meaningful state and next navigation. Assets show tag/equipment with service and record state separately. Stock shows item/bin and quantity/unit. Custody shows due/custody/service independently. No global employee list or serial-number column is added to availability.

Use Inter 400 for facts/body, 500 for record/control labels and 600 for headings/metrics; use the exact type/line-height roles rather than locally selecting sizes/weights. Form controls inherit the font. Mixed-script names use tested fallback without changing the content. One comfortable density expands naturally; do not fit rows by shrinking text.

Tables have relevant column sets. Audit does not show Quantity; movements do. Use tabular numeric alignment, quiet separators and semantic table headers. Operational text is 14–15px with 12–13px supporting context, not miniature poster typography. Primary action is black; warning/danger/color is used only where meaningful.

Long audit identifiers/reasons must not create one continuous concatenated wall. Initially expose the existing permitted Detail in a native expandable region. Separating actor/record/reason requires a typed projection of the same facts, with scope/SQL tests; never parse a joined string on punctuation. Short IDs have an accessible full-value detail; reasons retain the full encoded text. Do not fetch an actor's name merely because a concept displays a person.

Record detail uses bounded main content and a quiet context rail. Relevant facts and command controls precede lengthy history. Keep permitted status and command target visible. No photo placeholder, decorative retail image, useless tab or fake activity appears.

## 5. Executable task journeys

### Shared browse and record behavior

Search/filter/sort/pagination use existing accepted GET parameters. Detail/edit/save/back preserve supported local browse context, not arbitrary submitted URLs. Keep browser Back useful without private localStorage. One primary action per page; related secondary actions are quiet links.

Requesting a record still runs its server authorization. A disabled/hidden button is not the security boundary. Forbidden/private data must be absent from the response, not CSS-hidden.

Control states cover hover, focus, active, read-only/disabled, invalid and genuine pending behavior. Never fade an entire form or its help/error text with parent opacity. Optional pending enhancement must not replace the operation key, invent progress or leave controls disabled after errors/history navigation. Native browser navigation remains the baseline.

### Quantity stock and movement workbench (Day03)

Balance rows show fixed units and item/bin identity. Receive and Issue open their existing target selection/review. Read-only movement references link to immutable detail, where quantities/units and real recipient facts are authorized. Stock cells never become inline edits.

The neutral layout must not confuse balance with ledger delta or aggregate EA/M/KG/L. Count/adjustment and transfer flows keep their distinct review, independent reviewer and concurrency rules.

### Operation workspace and keyboard/scanner safety

Find tag is a separate read-only GET form. A keyboard scanner's Enter resolves identity; it does not submit a checkout, return, issue or approval command. Do not combine lookup and commit into one form or let automatic target changes silently replace the reviewed asset/bin.

Review screen shows actual target, quantity/unit or condition, consequences and required confirmations. The final action names the operation. Preserve original operation key, payload and expected versions on invalid/stale/unknown outcomes. No client delay or generic successful toast substitutes for a receipt.

### J00 — sign in, MFA, reset and forced password change

1. Open a neutral bounded login form; no workspace sidebar or large marketing panel.
2. Enter Username/password with existing autocomplete, labels and policy. Sign in is the only primary action.
3. Invalid/locked state uses safe generic wording. Keep username where appropriate, clear secret values, associate errors with fields.
4. Resolve forced password change and privileged MFA enrollment/challenge before business navigation. MFA Setup GET shows consent; BeginMfa/confirmation remain POST with antiforgery.
5. Reset uses the existing administrator-issued token workflow; no email delivery promise or self-service registration is implied.
6. One-time recovery/setup material stays behind appropriate reveal/confirmation and no-store rules. Never capture real secrets or send them to external design tools.
7. On success return only to a validated local route. A styling change must not repopulate password/token fields.

Short screens/mobile keyboards use a top inset with natural scroll, not an oversized vertically centered card that clips the action. Review 1366×768 and 390×667 as well as the standard fixtures.

Optional password visibility, if implemented later, is a real labelled button with state and local JS; default is hidden and forms work without the enhancement.

### J00b — administrator creates a managed account

1. Authorized administrator opens Accounts; current account/MFA requirements remain enforced.
2. Create account opens a clean bounded region using actual CreateAccountInput fields. Username, employee link, roles and initial password are grouped.
3. Choose only currently available employee and server-allowlisted roles; business roles still require active linked employee/department.
4. Show policy and role consequences using readable labels, not raw enum/permission strings.
5. Submit once by POST; invalid/stale feedback preserves safe selections and clears secret values.
6. Confirm through the existing authorized handoff. Lists never display passwords, recovery tokens or setup keys.

This is the safe translation of the Pharmacy signup reference. No public Register route, free role selector on login or changed identity policy is part of revision 4.

### J01 — find equipment, register it and print a label (U01 / Day02)

Find by tag -> authorized asset identity -> permitted register/edit or detail. New asset form groups actual catalog/tag/make/model/serial/location/condition fields; tag immutability and tracking rules remain. Detail shows QR label action without a decorative product-photo panel. Preserve safe list return, friendly validation/conflict messages, canonical QR payload and print quiet zone.

### J02 — receive or issue consumables (Day03)

Choose eligible item/bin -> enter quantity/unit/reference or recipient/reason -> review -> explicit receipt/issue POST -> immutable movement/result. Existing insufficient-stock, precision, active target and recipient validation remain. A color change cannot imply a pending posting already succeeded. Preserve exact same-operation recovery on unknown acknowledgement.

### J03 — transfer, count and independent adjustment review (Day04)

Transfer shows source/destination/unit and atomic paired effect. Count shows actual snapshot/observation/discrepancy; independent manager review remains separate from proposer/counter. On conflict display existing expected-version recovery and explicit reload/review. No generic edit-stock action or auto-approve shortcut.

### J04 — request and department decision (Day05)

Employee drafts/submits for a specific asset -> appropriate department queue -> reviewer sees actual submitted facts -> approve/reject. Exclude self-approval and other department/private draft data. Approved means equipment is assigned at checkout; it is not reserved. Represent cancelled/rejected as terminal branches rather than a successful future progress bar.

### J05 — checkout and return (Day06)

Approved request -> read-only physical tag lookup -> target/condition/due review -> explicit checkout. Show real open custody afterward. Return requires physical receipt, receiving location, condition and inspection/notes; damage/missing components follow existing validation/fault behavior. An ordinary return must not reactivate Lost/Retired service state.

Custody keeps DepartmentIdAtIssue scope even after personnel moves. Service faults preserve custody until physical return; overdue disappears when custody closes. UI labels must not replace these rules with shipping/delivery states.

### J06 — report fault and record clearance (Day07)

Open an authorized service/custody context -> report fault -> warehouse work/inspection -> manager closure after passed inspection -> separate clearance only when custody/fault blockers are gone. Notes invalidate previous pass as already implemented. Exceptional states use reasoned dedicated commands, not an editable generic state dropdown. Keep current controls above history and retain safe failed/stale/unknown recovery.

### J07 — answer an audit question (Day08)

Choose permitted history/report -> apply a bounded date range/search/sort -> read scope/counts -> inspect action/record/actor/time/reason and relevant authorized record. Use readable action labels while preserving stored codes. No Quantity column on audit, and no cross-unit summary on movements.

Operational audit remains WarehouseManager/Auditor; administrator-alone sees account/security/organization events. Employee cannot use audit/filter IDs to discover other personnel. Reconciliation is an authorized read-only checkpoint, never a Repair button.

The CSV operator tool stays outside web UI. No upload or raw data preview is added to the dashboard to imitate a reference feature.

## 6. Feedback and navigation recovery

| State | Required behavior |
|---|---|
| Successful query, no records | Explain empty initial/no matches/out-of-range page distinctly; relevant authorized next step |
| Query unavailable | Explicit unavailable result/retry, no zero or clean reconciliation claim |
| Invalid form | Summary plus associated field messages, readable errors, preserve safe draft, clear secrets |
| Stale/conflict | Preserve original intent/key/version as required by operation, explain reload/review; no blind resubmit with fresh version |
| Unknown outcome | No success/failure guess; retain exact same payload/key recovery and avoid follow-up queries that change intended recovery |
| Forbidden/not found | Safe contextual explanation, correct HTTP status, no hidden sensitive details |
| Session access changed | Real server rejection/security flow; no cached private record restored from browser storage |
| Warning/danger | Text/icon and color together; destructive action separated from ordinary submit |

Native navigation provides loading through the browser; do not inject fake skeletons or progress percentages. Live status announcements describe real completed or failed operations, never an artificial transition.

## 7. Verification and handoff

For each V4 slice in the UI plan (historical reference excluded), finish desktop/mobile, empty/populated/long-text/error/conflict/forbidden states, authority checks, keyboard/JS-disabled behavior and actual before/after evidence before expanding to another module.

Minimum visual fixture set: login and managed account form, warehouse/employee/manager/auditor/admin contexts, assets, stock with explicit unit, overdue/open/returned custody, damaged return/service hold, 500-character audit reason and unavailable report. Use synthetic fixtures only. Historical screenshot values are not live data and proposed drawings are not implementation evidence.

Keep exact units, signed ledger deltas, grouped display numbers without losing the existing three-decimal precision, full accessible identifiers and absolute Dhaka times. Use raw accepted input formats in editable controls. Test 0/1/many, max quantity, O/0/I/l/1, 500-character reason and mixed-script names with Inter loaded, delayed and blocked.

Check 1440×950, 1280×800, 768×1024, 390×844 and 320×800, plus 200%/400% zoom. Record focus visibility above navigation and mobile filters; do not claim full accessibility from no-overflow results. [W3C table guidance](https://www.w3.org/WAI/tutorials/tables/) and [focus guidance](https://www.w3.org/WAI/WCAG22/Understanding/focus-not-obscured-minimum.html) inform the checks.

Run the primary validator when code changes and appropriate real SQL/Identity/device gates on the integration candidate. V4 implementation evidence (historical reference excluded) records the executed checks and remaining gates. The earlier reference review (historical reference excluded) remains a documentation-only historical record.
## Revision 4 runtime decisions

- Home retains password/MFA prerequisites and task links. Business navigation has one Dashboard at /reports; administrator-only retains the access workspace. Mobile Home follows the permitted dashboard/workspace destination.
- The attention panel selects a nonempty department-decision, overdue, approved-request or service-attention card in that order, then falls back to open custody. It reads at most five records through IReportingQueries with the same kind/view and fresh application authorization. A second bounded stock panel appears only when the authorized summary includes stock access. These are independent reads, not a transactionally frozen snapshot; changed records may move between reads.
- Report columns follow record kind. Full authorized audit actor/record IDs, event codes and reasons remain encoded inside native disclosures. Optional typed fields in ReportRow are populated only by the existing scoped audit/history projection; legacy search text remains internal to the same query. No display-string parsing, extra personnel join or new export route.
- Managed account creation is a full-width native disclosure before the account list in both DOM and visual order. Validation opens it and clears the password. The header anchor is enhanced locally to open it; the native summary remains usable without JavaScript.
- Filters use server GET state. History range remains visible when advanced controls are collapsed, including the exclusive end date. Explicit POSTs retain submitter names, antiforgery tokens, operation keys and row versions. Pending navigation uses the browser's native progress; controls are not disabled before serialization.
- Authenticated HTML stays no-store. Only the exact public versioned Inter WOFF2 gets immutable public caching; CSS/JS remain versioned by the existing tag helper. No user data is cached by that font policy.






