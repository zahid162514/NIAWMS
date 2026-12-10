# Reporting, audit and pilot import

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: B08 BUILD-READY; 425 offline tests passed, features frozen. G08 SQL acceptance remains DEFERRED / NOT RUN until Day09.** See actual evidence (archived: `docs/archive/revision6/evidence/day-08.md`) and [Day09 handoff](../operations/sql-integration.md). Requirements: FR-23, FR-33–34, FR-40–45; NFR-03, NFR-05–07, NFR-09. Security: S04, S06, S08, S11–14. Outcome: trustworthy scoped views and a resumable, authorized pilot-data loader. Feature freeze follows this day.

Day08's original captures use revision 3. The subsequent owner-authorized UI revision 4 (historical reference excluded) is implemented offline; see V4 evidence (historical reference excluded) and the 429-test follow-up. Dashboard behavior follows its unchanged authority/query contracts and the [UX dashboard contract](../design-system/workflows.md#3-dashboard-contract): role-scoped cards, attention queues, supported drilldowns, as-of times and explicit units. Match summary/list predicates, distinguish unavailable from zero, keep service state separate from custody, and omit low-stock metrics unless thresholds are actually implemented. Reference screenshots and concept numbers are design guidance only.

## Entry conditions and scope

B01–B07 are build-ready; G01–G07 SQL acceptance is deferred to Day09. Reporting reads operational records; it never repairs balances or overrides history. Build paginated tables and simple totals. Custom analytics/charts, PDF/CSV exports, email alerts, low-stock notification engine and web file uploads are deferred. CSV input is a restricted operator tool for approved pilot loading.

## Decisions

| ID | Decision | Reason / consequence |
|---|---|---|
| D08-01 | Read-only projections scoped before count/materialization | Avoid IDOR, count leakage and unnecessary employee data exposure |
| D08-02 | Overdue computed from open custody and checkout due time | No scheduler or duplicate notification records required |
| D08-03 | Ledger reconciliation is an explicit check, never an auto-repair query | A mismatch blocks launch; fix the cause using reviewed operations |
| D08-04 | Dry-run whole import first; apply atomic rows with durable source provenance | Invalid data detected early; interrupted batches resume without duplicate opening receipts |
| D08-05 | Operator loader authenticates through Identity password/lockout/MFA services | No arbitrary ActorId CLI flag; credentials prompted securely, not passed in process arguments |
| D08-06 | Owner confirmed assignment department is DepartmentIdAtIssue | Keep reports consistent with Day06 custody access after personnel moves; supersedes the draft current-department sketch |
| D08-07 | Owner selected local SQL Server for Day09 initial integration | SQL access/version remains to be verified; SSMS is optional and hosting remains undecided |
| D08-08 | CSV modes cover assets and opening stock only | Existing authorized screens prepare accounts/personnel/catalog/locations; no unspecified bulk identity loader |
| D08-09 | Asset CSV explicitly requires Make and Model | Match ordinary asset-registration validation rather than invent values |
| D08-10 | Dashboard lives at /reports and is linked from home/navigation | Preserve home security tasks; four role-appropriate cards and matching filtered tables, no fake charts. Approved-request counts are informational; future/expired approval does not promise checkout eligibility |
| D08-11 | Owner-authorized V4 presentation composes bounded existing report queries and typed audit display fields | DashboardPage combines the existing Dashboard and at most five scoped rows per panel; ReportRow adds nullable ActorId/RecordId/RecordType/Reason populated only inside authorized audit/history projections. No migration, permission expansion or persisted event-code change; SQL translation is checked offline, execution remains Day09. |
| D08-11 | Apply requires Imports:Enabled + Operations:MaintenanceMode and rejects Operations:ReadOnly | No command-line maintenance bypass; drain the single web instance before loading |
| D08-12 | Dry-run results are transient; successful row provenance is append-only | No raw failed CSV rows in the database; batch metadata is Running/Completed, authentication may update Identity bookkeeping |
| D08-13 | MFA enrollment creation starts via CSRF POST after a read-only consent page | Correct an existing GET write discovered while checking maintenance/read-only boundaries |

## Query and import diagrams

```mermaid
flowchart LR
    User[Authenticated report request] --> Scope[Resolve current permission and row scope]
    Scope --> Query[Bounded SQL projection]
    Query --> DB[(Operational database)]
    DB --> DTO[Minimal authorized fields and totals]
    DTO --> View[Paginated Razor view]
```

```mermaid
flowchart TD
    File[Approved local CSV] --> Dry[Parse and validate whole batch]
    Dry --> Errors{Any invalid rows?}
    Errors -->|Yes| Report[Row-number error report; no writes]
    Errors -->|No| Auth[Explicit apply with authenticated operator]
    Auth --> Row[Stable source key and row hash]
    Row --> Command[Normal authorized application command]
    Command --> Tx[Business data plus import provenance plus audit in one transaction]
    Tx --> Reconcile[Counts and quantities compared to source]
```

## Report design and example query

Required views: dashboard asset/stock/request/overdue summaries, asset register, assignments, item/bin balances, movement history, asset history and restricted audit. Employee gets permitted availability and own requests/custody; department manager gets department/own activity; warehouse roles get operational scope; Auditor gets read-only pilot views; Admin alone gets security/account audit only.

Index EmployeeId/open custody, checkout due time, request department/state, normalized tags/codes, ledger item/location/time and audit entity/time. Page size25/max100, deterministic tie-break by Id, bounded date range, allowlisted sorts. No user-controlled SQL expressions.

**Infrastructure scoped query sketch:**

```csharp
var query = db.AssetCustodies.AsNoTracking()
    .Where(x => x.ClosedAtUtc == null);

if (actor.Permissions.Contains("Custody.ReadAll"))
{
    // Pilot warehouse scope is still enforced by the query adapter.
}
else if (actor.Permissions.Contains("Custody.ReadDepartment")
         && actor.DepartmentId is Guid departmentId)
{
    query = query.Where(x => x.DepartmentIdAtIssue == departmentId
        || x.EmployeeId == actor.EmployeeId);
}
else if (actor.EmployeeId is Guid employeeId)
{
    query = query.Where(x => x.EmployeeId == employeeId);
}
else
{
    throw new RuleException("Forbidden");
}

var overdue = from custody in query
              join checkout in db.Checkouts on custody.CheckoutId equals checkout.Id
              where checkout.DueAtUtc < clock.UtcNow
              select custody;
```

This is a fragment, not a complete endpoint: enforce the report permission before it, project only authorized DTO fields, apply bounded pagination, and count on the same scoped query. ActorContext comes from Day 01, not form input. Assignment department uses DepartmentIdAtIssue, confirmed by the owner on 16 November 2026; historical request approval remains scoped to DepartmentIdAtSubmission. Production code reuses CustodyStore.Scoped and RequestStore.Scoped with independent permissions, fresh employee/department scope and no client-submitted actor.

Dashboard available means active InService assets with no open faults/custody; issued and service-status counts can overlap. Label them as separate measures. Current on-hand equals available stock in this pilot. Returned custody disappears from overdue immediately; equality with due time is not yet overdue.

**Read-only reconciliation query sketch:**

```sql
WITH Ledger AS (
    SELECT CatalogItemId, StorageLocationId, SUM(SignedQuantity) AS Total
    FROM dbo.StockMovementLines
    GROUP BY CatalogItemId, StorageLocationId
)
SELECT COALESCE(b.CatalogItemId, l.CatalogItemId) AS CatalogItemId,
       COALESCE(b.StorageLocationId, l.StorageLocationId) AS StorageLocationId,
       b.Quantity, COALESCE(l.Total, 0) AS LedgerQuantity
FROM dbo.StockBalances b
FULL OUTER JOIN Ledger l
  ON l.CatalogItemId = b.CatalogItemId
 AND l.StorageLocationId = b.StorageLocationId
WHERE b.Id IS NULL OR b.Quantity <> COALESCE(l.Total, 0);
```

Expected result is zero rows. Run at a quiescent checkpoint or a consistent database snapshot, not a moving comparison of separate queries. Also check duplicate open custody, checkout/request mismatches and transfer lines summing to zero.

## Import schema and algorithm

Prepared migration `20261115192629_ImportProvenanceAndReportIndexes` (not applied): ImportBatch has source namespace, file hash, actor/time, running/completed state and counts; dry-run returns a transient validation result without import-table writes. ImportRow has record type, source namespace/key, row hash, result ID and outcome. Unique `(SourceSystem, RecordType, SourceKey)` protects across batches and operators. Persist successful row results only; report rejected row numbers/codes transiently without raw employee fields. See the [actual loader contract and templates](../data/README.md).

CSV template examples:

```csv
SourceKey,ItemCode,AssetTag,SerialNumber,Make,Model,LocationCode,Condition
asset-001,CAMERA,SYNTH-IMPORT-001,SYNTHETIC-001,Demo,Field camera,A,Good
```

```csv
SourceKey,ItemCode,LocationCode,Quantity,Reference
opening-001,HDMI,A,100,PILOT-OPENING
```

Prepare departments/employees/catalog/locations first, then assets and opening stock. Dry-run validates encoding/headers, file/row size limits, types, references, normalized uniqueness, fixed units, quantity bounds and duplicate keys across the complete file. Any invalid row prevents apply of that file until corrected. Immediately revalidate during actual apply because data may have changed after the preview.

The console tool verifies Identity credentials, lockout, active state, forced-password-change restrictions and MFA through a testable `IOperatorAuthenticator`. No password/token in argv, environment logs or saved CSV; read securely from the terminal. This is not a public endpoint. The two implemented modes require existing asset-management or stock-posting permissions. Identity/employee/master records are prepared through their existing authorized screens; no additional CSV modes are implemented. Admin is not a universal business bypass.

For each row, reserve the source key and stage its ImportRow success in the same unit of work as the normal application command. Internal provenance metadata can accompany the command; it cannot replace authorization. Same source key/hash returns existing result; changed hash is a review conflict. Interrupted batches retain per-row outcomes and resume safely. Never commit a business receipt and only later write its deduplication marker in a separate transaction.

## Security, UI and targets

Keep source CSVs outside Git and the web root; no upload endpoint. Limit diagnostic errors to row numbers/codes and necessary identifiers. Audit account/warehouse imports with the actual operator. Do not send real organization data to external AI services. Obtain owner confirmation of retention, support and recovery objectives by this day.

Targets: Application `Reporting/Contracts.cs` (IReportingQueries/DTOs), `Import/`; Infrastructure `Reporting/`, `Import/`; Web report/dashboard/audit controllers/views; the Web --pilot-import console entry point using the same application registrations; `docs/data/` synthetic templates and import/reconciliation instructions. The console mode must not start the public web server or bypass maintenance-mode checks.

## Build order and acceptance

1. Add scoped report adapters, DTOs and indexes; test rows and totals for each role.
2. Build tables/filter controls and query-derived overdue/dashboard views.
3. Implement operator authentication, dry-run validation, atomic provenance and resumable loading.
4. Rehearse synthetic input validation now and freeze features; queue actual staging import/reconciliation for Day09.

- [ ] Unauthorized IDs, pagination totals and filters disclose no other employee/department data.
- [ ] All balances equal ledger sums; custody and request states reconcile.
- [ ] Overdue time boundary and returned-item removal pass with a fake clock.
- [ ] Dry-run writes nothing; invalid file cannot apply; replay and interrupted resume create no duplicate receipts.
- [ ] Changed source-row hash conflicts even under a different operator/batch.
- [ ] Failure between business save and import marker cannot commit a partial row.
- [ ] Loader fails authentication/MFA/permission tests; actual verified source totals match staging records.

## UI contract — Reporting

Source implementation, 26 November 2026. Runtime acceptance pending.

- All seven report kinds now use typed column labels, search hints, descriptions and accurate sort labels based on the existing authorized row projection. Movement rows represent ledger lines rather than unique movements; assignment time is the checkout due time. Asset history retains the selected asset ID. Report category navigation uses existing role permission families; server authorization remains authoritative.
- GET search, scope, sort, pagination and date parameters are unchanged. Date bounds are inclusive start and exclusive end in Dhaka time, maximum 366 days. Applied filters, query-request time, matching-row totals and current page remain visible in results and print output. Reports are not a frozen snapshot across pages.
- Audit events retain human-readable labels, raw event codes, full record and actor IDs, and encoded reasons in a shared native disclosure. No new identity lookups or additional sensitive data are fetched. The security directory retains its existing 25-row paging without claiming a total. Multi-role administrators with operational audit permission are not directed to the operational report as though it were a security filter.
- Print current page uses the existing browser print handler, not a full report export. Collapsed audit details are hidden in print; expanded details may be printed. Users should handle printed audit data securely. Print pagination, large records and device layout require browser verification.
- Unavailable reports retain HTTP 503 and show retry, request reference and workspace recovery. Invalid filters retain HTTP 400; asset history can reset filters when the original asset ID is valid. No database failure is shown as an empty result.
- Consistency checkpoint keeps four independent authoritative counts, indicates clean vs investigate, and explains that overlapping mismatch counts are not a unique incident total. It remains strictly read-only and not a complete release gate.
- No new endpoint, database schema, seed data, business rules or production dependencies. Existing role checks, MFA, scoped reads and immutable histories remain unchanged. Full-dataset exports, name resolution for audit actors, cross-scope audit querying and report-specific aggregate analytics are outside this package.

Verification: U15 evidence (historical reference excluded). Next: U16 mobile workflow optimization.

## UI contract — Dashboards

26 November 2026. Cumulative source implementation on U03; no database migration, seed data, new dependency or modification of Application/Domain/Infrastructure. Existing report scopes and business predicates remain authoritative.

## Product and interaction contract

- `/reports` retains the existing read-only dashboard entry point for inventory roles. System administrator-only accounts continue to use Home/Index with the existing security gates and account/organization/audit shortcuts; no fabricated account KPI is introduced. Multiple roles use the union of existing permission families for action visibility; the role description uses a deterministic warehouse-manager, operator, department-manager, employee, auditor precedence.
- Quick actions surface existing authorized routes. Manager gets stock review; operator gets stock posting and physical counts, department manager gets independent request approval, employee gets request creation, auditor gets read-only stock/custody. All catalog roles retain tag lookup; maintenance read links use the existing permission family. Permission checks on destination services are unchanged.
- KPI counts come from `IReportingQueries.DashboardAsync`. Semantic urgency replaces position-based dark emphasis; nonzero overdue is danger, pending decisions/service attention warning, approved requests action, zero neutral. Availability is current only; approval does not reserve equipment. No false chart, additive total, utilization, stock threshold, forecast or return-today metric.
- `DashboardPresentation.QueueCards` renders every relevant scoped queue, including zero states. Overdue → pending decisions → approved requests → service → open custody → personal requests. Each query has page size five. Custody lists sort by earliest due date, pending by oldest creation, other queues newest first. Queue totals use their own query result, not the earlier summary snapshot. Explicit due/created/updated labels and context-specific empty states. Counts can overlap and records may change between queries.
- Open/overdue custody, pending requests and own requests use existing matching operational filter routes. Available/service/approved card links retain exact filtered reporting routes; issue quick action links to approved handovers. Asset register, stock and movement history shortcuts use operational routes. Stock zero filter remains a scoped report because stock directory has no zero-only option. No route changes to the existing screens.
- Stock preview is conditional on the authorized summary; displays item/location and zero balance counts, five balance rows with each fixed unit and a horizontal-scroll region on narrow screens. No aggregate quantity across units. Audit/reconciliation links follow existing summary flags.
- Reads are sequential to avoid shared EF context concurrency. Additional bounded reads can increase dashboard latency: up to four queue reads with the current four-card service contract plus stock preview where authorized. Existing DB/timeout 503 behavior is retained for any failed query; no fake empty state or partial false success. Refresh is an ordinary GET. There are no client-side async fetches, skeletons or new JS dependencies. No writes are initiated by dashboard links.
- Dashboard uses reusable metric, queue and stock partials with dedicated scoped CSS, U01 tokens, native links and focusable stock table region. Responsive layout: one/two-column actions and metrics on mobile, adaptive grid on wider screens; 320px and keyboard/print behavior require real browser verification. No new runtime screenshots are claimed.

## Deferred scope

Pending count/adjustment queue counts, due-today, richer audit/administration KPIs, unified report filtering, charts requiring disjoint status counts, real performance measurements and multi-role usability tests are not added without verified query definitions. Those belong to subsequent module/acceptance work. Next: U05 — data tables, search, filters and pagination.

Run `node scripts/ui/dashboard.test.cjs` plus the U01–U03 scripts, then `dotnet test NIAWMS.sln` with the .NET 10 SDK. Test every preview role, manager/employee/security gate, role switching, zero/large datasets, keyboard, 320/390/768/1024/1440 widths, refresh and failure paths. Profile SQL latency on the approved acceptance environment only. See evidence (historical reference excluded).
