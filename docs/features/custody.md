# Checkout, custody and inspected returns

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: B06 BUILD-READY, 16 November 2026; 326 total offline tests pass. G06 / INT08–INT11 SQL acceptance DEFERRED to Day09.** See actual Day06 evidence (archived: `docs/archive/revision6/evidence/day-06.md`). Requirements: FR-27–33, FR-45; NFR-01–03, NFR-09. Security: S04–07, S11. Outcome: approved equipment has exactly one custodian, and every physical return records condition and inspection.

## Entry conditions and integration boundary

B05 is build-ready; G05 SQL acceptance is deferred to Day09. Reuse asset identity, requests, current actors and shared transaction executor. Today also creates minimal MaintenanceTicket persistence and a return-fault application contract; Day 07 expands that module. This dependency is intentional: damaged returns cannot be released as available even for one day.

## Decisions

| ID | Decision | Reason / consequence |
|---|---|---|
| D06-01 | Open custody is a separate relation; service status remains on Asset | Faults/loss while issued preserve the responsible employee |
| D06-02 | Filtered unique index on open custody plus asset/request rowversion | Database blocks duplicate custodian; version detects conflicting lifecycle changes |
| D06-03 | One checkout per approved request; one return per custody | Natural uniqueness supplements operation-key replay protection |
| D06-04 | Physical receipt and required inspection recorded in one return operation | No half-return state in pilot; missing/damage routes to maintenance hold |
| D06-05 | Touch asset UpdatedAtUtc even when service state remains InService | New custody/fault side tables must contend on the shared asset row |
| D06-06 | Kind=Custody operation result returns custody ID and null balance for issue and return | Shared receipt/replay supports a stable custody/history destination without quantity effects; existing result kinds remain compatible |
| D06-07 | Freeze department at issue; current manager membership controls read scope | Own custody remains visible after an employee move; the new department does not automatically inherit old custody history. Asset context reloads current manager department and never exposes out-of-scope names/IDs/due dates |
| D06-08 | Good/Fair only at issue; every return needs explicit physical receipt, condition, inspection and notes | MissingComponents needs a description. Damage/missing components cannot pass inspection. A Failed inspection creates a fault even when outer condition looks Good |
| D06-09 | Parent guards, asset update lock, request update lock, custody update lock | Shared category/item/warehouse/location locks precede lifecycle locks; recheck reference identities and active flags after locking. Deadlocks roll back safely, never force a mutation |
| D06-10 | Explicit expected request/asset versions for issue; custody/asset/request versions for return | Stale forms retain their original key/versions. Unknown outcome retries exact intent without follow-up reads. Request Issued→Returned→Closed stores both return/close timestamps and separate audit events in one commit |
| D06-11 | Immutable Checkout/ReturnRecord/ServiceAction and frozen custody identity | SQL natural/composite uniqueness and append-only application guards complement each other. Runtime may update only AssetCustodies.ClosedAtUtc; final SQL rights/operation proof is deferred |
| D06-12 | Archive refuses open custody or unresolved faults; service is separate from custody | Basic catalog shows use/service status without unscoped custodian details. Physical return preserves Unavailable/UnderMaintenance/Lost/Retired and may receive an inactive/transferred custodian's equipment |
| D06-13 | Minimal return-fault staging contract has no independent save/commit | Day07 extends MaintenanceTicket, ServiceAction and IMaintenanceOperations rather than creating duplicates. Existing return inspection is immutable evidence |
| D06-14 | Relational DTO projections expose server-translatable members before paging/filtering | Offline ToQueryString checks caught and corrected constructor-only projections in custody and dependent Day05 request queues/asset picker; no client-side filtering fallback |

## Checkout and return diagrams

```mermaid
sequenceDiagram
    actor Operator
    participant Equipment
    participant Assets
    participant SQL
    Operator->>Equipment: Checkout request + scanned AssetId + key
    Equipment->>SQL: Begin idempotent transaction
    Equipment->>Equipment: Scope, Approved, dates, active requester
    Equipment->>Assets: Require exact approved asset and eligibility
    Assets->>SQL: Check service/fault/custody and touch asset version
    Equipment->>SQL: Checkout + custody + request Issued + audit
    Equipment->>SQL: Commit operation receipt
    Equipment-->>Operator: Custody reference and due date
```

```mermaid
flowchart TD
    Scan[Scan asset or enter tag] --> Open[Resolve permitted open custody]
    Open --> Inspect[Physical receipt plus condition and missing notes]
    Inspect --> Healthy{Healthy and no service block?}
    Healthy -->|Yes| Close[Close custody and request; update receiving bin]
    Healthy -->|No| Hold[Close custody; create fault or preserve existing hold]
    Hold --> Keep[Preserve Lost or Retired status if present]
    Close --> Tx[Return record and audit committed atomically]
    Keep --> Tx
```

## Schema, contracts and eligibility

Prepared migration `20261115175034_EquipmentCustodyAndReturns` (not applied) creates Checkouts, AssetCustodies, ReturnRecords, MaintenanceTickets and ServiceActions. Checkout has unique RequestId and immutable asset/employee/department/due snapshots. Custody has unique CheckoutId and filtered unique open AssetId. A composite FK binds its asset/employee/department to the actual checkout. ReturnRecord has unique CustodyId and a composite FK to the actual custody/asset; a ticket's optional source return is unique and bound to the same asset. Restrict deletion; index open employee/department and checkout due-date queries. Request lifecycle timestamps and CHECKs extend Day05; Custody is a non-stock receipt kind.

**EF uniqueness/concurrency mapping:**

```csharp
custody.HasIndex(x => x.AssetId)
    .HasDatabaseName("UX_Custody_OneOpenPerAsset")
    .IsUnique()
    .HasFilter("[ClosedAtUtc] IS NULL");
custody.HasIndex(x => x.CheckoutId).IsUnique();
custody.Property(x => x.RowVersion).IsRowVersion();
checkout.HasIndex(x => x.RequestId).IsUnique();
returns.HasIndex(x => x.CustodyId).IsUnique();
```

This uses SQL Server's filtered index, not a unique `(AssetId, ClosedAtUtc)` tuple. Verify generated SQL and direct constraint failure on the isolated test database. [EF Core filtered indexes](https://learn.microsoft.com/en-us/ef/core/modeling/indexes).

**Command shape:**

```csharp
public sealed record CheckoutAssetCommand(
    Guid RequestId, Guid ScannedAssetId,
    AssetCondition ConditionOut,
    byte[] RequestVersion, byte[] AssetVersion, Guid OperationKey);

public sealed record ReturnAssetCommand(
    Guid CustodyId, Guid ScannedAssetId, Guid ReceivingLocationId,
    AssetCondition ConditionIn, string MissingComponents,
    InspectionOutcome Inspection, string InspectionNotes, bool PhysicalReceived,
    byte[] CustodyVersion, byte[] AssetVersion, byte[] RequestVersion,
    Guid OperationKey);
```

Due date, employee, operator and issue timestamp come from approved request/server state. If an issue condition indicates damage, do not issue; route to a fault. Server rules must not trust the label alone.

Checkout eligibility requires active catalog/asset/requester, request Approved, requester still in its submitted department, current UTC >= RequiredFromUtc and < ExpectedReturnUtc, scanned asset equals approved AssetId, asset InService, no open tickets, no active custody. Validate references inside the transaction with Day 03's guards. Approved requests competing for one asset are expected; only one checkout can succeed.

## Atomic operation design

**Checkout pseudocode:**

```text
authorize warehouse issue permission + MFA; validate input/key
execute idempotently in one transaction:
    load scoped request and exact asset
    guard active parent references; validate request/eligibility facts
    stage asset touch (force UpdatedAtUtc modified)
    create Checkout and open AssetCustody
    move request Approved -> Issued with its rowversion
    stage audit and stable result; save; commit
```

**Shared asset touch — Infrastructure fragment:**

```csharp
var assetEntry = db.Entry(asset);
assetEntry.Property(x => x.UpdatedAtUtc).CurrentValue = clock.UtcNow;
assetEntry.Property(x => x.UpdatedAtUtc).IsModified = true;
// Existing configured RowVersion supplies the original-value predicate.
```

Without a real UPDATE, a configured rowversion on an otherwise unchanged asset does not protect a new custody row from a simultaneous service-state change.

Return transaction loads scoped open custody, checkout/request and asset; checks scanned identity and required receiving-bin/inspection input; closes custody; inserts ReturnRecord; updates condition/bin; transitions request Issued→Returned→Closed with both history events; touches asset; stages any fault/hold; writes audit/receipt; commits. Service status is not unconditionally reset. Existing Unavailable/UnderMaintenance/Lost/Retired holds survive a healthy physical return unless a separate permitted clearance applies. Damaged/missing return creates a ticket and UnderMaintenance unless Lost/Retired must remain.

Duplicate same-key return resolves the original result. Different-key return hits closed state/unique CustodyId and does not create another inspection/ticket. Known unique-custody conflicts become “already issued”; other SQL failures must not be mislabeled as ordinary contention. A failing fault/audit insert rolls back the entire return.

## Security and UI

Only warehouse roles issue/receive returns. Requester cannot choose another custodian or override due date. Department manager approval does not confer checkout permission. Employees see own custody, department managers own/department custody, warehouse roles and authorized auditor pilot-wide custody. No generic editable custodian/status fields.

Screens: scan/tag lookup, approved request match, issue confirmation with employee/due/condition, active custody list, return form with inspection/missing notes/receiving bin, result/history. QR GET only identifies; a token-protected explicit POST performs issue/return. Handle stale forms with a refresh link and safe explanation.

Implemented targets: Domain `EquipmentOperations/Checkout.cs`, `AssetCustody.cs`, `ReturnRecord.cs`, request lifecycle and Asset handover/return/hold methods; Application `EquipmentOperations/Custody/ICustodyService` (in Contracts.cs) and CustodyService, plus `Maintenance/ReturnFaultOperations.cs` (`IMaintenanceOperations` and `IReturnFaultStore`); Infrastructure CustodyStore/CustodyMapping and ReturnFaultStore; Web CustodyController/Custody views/presentation. Requests, asset context and navigation link the actual handover/history. Test-only synthetic adapters remain outside production.

## Ordered work and acceptance

1. Implement schema constraints and minimal maintenance persistence before return logic.
2. Implement checkout eligibility/transaction; test request/asset concurrency and unique indexes.
3. Implement inspected return with fault hold and preserved exceptional state.
4. Build scan/tag and custody views; run actual phone issue/return with separate synthetic role accounts.

- [ ] Day09 INT08: independent SQL checkout races prove one open custody/Issued request and loser Approved. Offline fixture/browser checks pass; SQL proof remains pending.
- [x] Offline: duplicate issue, wrong scan, inactive requester/master data, changed department, expired/not-started dates and missing MFA fail without custody effects.
- [ ] Day09 INT11: cancel/issue SQL race proves one consistent committed winner. Synthetic orchestration passes, not engine evidence.
- [ ] Day09 INT09/10: SQL return replay/uniqueness and injected post-insert/pre-commit failure prove rollback. Offline replay/fault-staging rollback passes.
- [x] Offline: damaged/missing/failed-inspection return creates a hold; ordinary healthy return preserves all holds including Lost/Retired.
- [x] Offline routes/browser: own/department/auditor scopes, private asset context and read-only tag lookup pass. Actual phone/device acceptance remains pending.

Run INT08–11 and request/identity regressions. Race tests need independent connections and deliberate contention, respecting shared lock ordering.

## UI contract — Custody

## Scope and behavior
- A common `_TagScanner` partial appears in asset lookup, custody lookup, maintenance lookup, checkout and return tag forms. Manual input and keyboard-style tag scanners remain the baseline.
- Optional camera enhancement uses the browser's native `BarcodeDetector` and `getUserMedia` only in secure contexts. It never opens a scanned URL or submits a transaction. The decoded QR payload is sent as an encoded query value to the same-origin `Assets/ScanTag` GET endpoint. The server accepts only the exact canonical HTTPS asset link from `AssetLinkOptions.ForAsset`, performs existing authorized asset lookup, and returns the tag only. The operator verifies it and explicitly submits the existing lookup or match form. Camera streams stop on completion, stop, errors, submission, hidden document and page exit; late permission results are discarded. Unsupported browsers, denied permission and unreadable labels retain manual entry.
- Approved queue links to shared tag lookup. Checkout retains the approved requester, department, purpose, dates, blockers and correct asset match. After matching, the scan form is replaced by a read-only match confirmation, avoiding accidental rescans while entering details. Checkout uses explicit good/fair radio options and a separate POST.
- Return keeps a matched asset summary, receiving location, condition, inspection, missing parts, notes and explicit physical receipt. The client requires missing-component notes when condition is MissingComponents and warns/blocks Passed for damage or missing parts. It never clears or changes service state locally. The original server rules govern the actual result.
- On HTTP 409, no new checkout/return submission form is exposed. Original attempt information and concurrency tokens are retained; restart explicitly discards unsaved edits. Recoverable return validation maps known domain errors to visible controls. Unknown outcomes retain the original operation key, versions and exact submitted details in the retry screen.
- Confirmed receipts are set only after successful existing service calls, consumed only for the matching authorized custody record, and separate custody closure from service status. Existing fault links are preserved.
- Styles use semantic foundation tokens and 48px operational touch targets. Native form controls remain usable without scripts.

## Boundaries
No business-layer, schema, migration, seed data or production dependency changes. Native QR detection is not universally available (notably many Firefox/Safari environments); there is no bundled decoder fallback. Camera verification needs a compatible browser, configured canonical HTTPS public origin and physical label. A camera scan is advisory; the existing server match and physical confirmation remain necessary. Static and mocked checks do not establish real-device usability or WCAG conformance. U11 is stock receipts, issues and transfers.

## Local acceptance
Run `dotnet test NIAWMS.sln` with the required SDK and existing preview/SQL setup. Verify correct, wrong, foreign and unreadable QR codes, permission denied, camera stop/navigation, keyboard scanner and no-JS lookup. Test blocked and stale handovers, failed inspection, missing components, duplicate/replayed operations, existing service hold, 320–1440px layouts, keyboard focus and actual print/scan on a device. Use an isolated database for any real transaction acceptance.
