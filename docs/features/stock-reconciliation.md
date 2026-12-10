# Transfers, counts and adjustments

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: B04 built offline; G04 / INT05–INT07 SQL execution DEFERRED to Day09.** See actual evidence (historical reference excluded). Requirements: FR-18–22, FR-45; NFR-01–03. Security: S04–07, S11. Outcome: atomic bin transfers and independent, traceable discrepancy review.

## Entry conditions and scope

B03 is build-ready with the SQL executor implementation and offline orchestration tests; real transaction verification is deferred to Day09. Reuse it without a second inventory write path. One stock item per movement/count; two bins in one warehouse; no inter-warehouse or unit conversion. There is no direct “set balance” form.

## Decisions

| ID | Decision | Reason / consequence |
|---|---|---|
| D04-01 | A transfer is one header and two signed lines | Both legs and balances commit together; aggregate quantity is conserved |
| D04-02 | Count stores snapshot quantity AND rowversion | Any intervening balance update makes the count stale even if quantity later returns to the same value |
| D04-03 | Different warehouse manager reviews counts/adjustments | Role combination does not permit self-review; at least two people are needed |
| D04-04 | Zero variance still posts a count and contends on balance version | Audit the completed count without creating a zero ledger movement |
| D04-05 | Posted errors are corrected by new linked movements | Ordinary transfer permission can make a reasoned compensating transfer; direct quantity adjustment needs review |
| D04-06 | 15 November: keep Day03 ExecuteAsync/PostedOperation and add ExecuteResultAsync/OperationResult with stored ResultKind | Existing movement receipts default to Movement; Count/Adjustment results link to their real record rather than pretending every action creates a movement |
| D04-07 | OpenCount is an idempotent POST and provisions a zero balance inside its transaction when absent | Flush that new row before capturing its actual SQL rowversion; a GET never opens a persistent snapshot |
| D04-08 | Draft count is counter-only; submitted/history records are available to stock readers | Current owner/manager authority is rechecked before replay; role combinations never permit self-review |
| D04-09 | Observation, cancellation and review require reasons; clients send expected record version and stable key | Submitted facts are immutable; terminal records cannot be edited/deleted through the context |
| D04-10 | A compensating transfer must reverse the linked transfer’s bins for the same item; partial positive quantities are allowed | Apply ordinary permission/available-stock rules and keep the original record unchanged |
| D04-11 | Preview adds a separate synthetic WarehouseManager business role | Allows independent operator/manager demos only in the isolated preview; production authentication is unchanged |
| D04-12 | Movement list is a ledger-line list; order includes line ID after time/header ID | Transfers expose both legs with stable paging and explicit quantity labels on mobile |

## Workflow diagrams

```mermaid
flowchart LR
    A[Bin A balance] --> T[One transfer transaction]
    T --> B[Bin B balance]
    T --> L[Ledger minus A plus B]
    T --> U[Success audit and receipt]
    Fail[Any failure] --> R[Roll back all effects]
```

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Submitted: record physical count
    Draft --> Cancelled: abandon
    Submitted --> Posted: different manager and current snapshot
    Submitted --> Rejected: review rejects
    Submitted --> Cancelled: counter cancels or recounts
    Posted --> [*]
    Rejected --> [*]
    Cancelled --> [*]
```

Create a new count to recount; never mutate the original snapshot after submission. A stale posting returns `StaleSnapshot`, rolls back and leaves the count Submitted. The counter can cancel it and open a new count; cancellation is a separate audited, version-checked action. A reviewer's explicit rejection uses Rejected. Do not mark a failed posting as a successful adjustment.

## Schema and commands

Migration `InventoryCountsAndAdjustments`: InventoryCount includes item/location, snapshot quantity/version, counted quantity, counter, time, state, reason, reviewer and rowversion. AdjustmentProposal includes signed delta, reason, proposer/reviewer, optional related movement and state/version. Add unique filtered indexes on StockMovement.CountId and AdjustmentId when non-null. Add a reviewer-differs-from-proposer check where both are stored on the same row.

Actual Application contracts are in `Inventory/ReviewContracts.cs`: TransferStockCommand; OpenCountCommand (with OperationKey); SubmitCountCommand; CancelCountCommand; CountDecisionCommand; SubmitAdjustmentCommand; AdjustmentDecisionCommand. Every mutation has a stable operation key. Submission/cancellation/decision carry the expected record rowversion and mandatory reason; decision carries approval/rejection, never an actor or reviewer. IStockReviewService coordinates; only IStockPostingService writes balances. Actor/reviewer and timestamps are server-derived.

**Domain transfer sketch — inside the existing transaction:**

```csharp
if (from.Id == to.Id || quantity <= 0m)
    throw new RuleException("InvalidTransfer");

from.ApplyDelta(-quantity, unit, now);
to.ApplyDelta(quantity, unit, now);
var movement = StockMovement.Transfer(receiptId, actorId, now, itemId,
    from.StorageLocationId, to.StorageLocationId, quantity, unit,
    from.Quantity, to.Quantity, reason, relatedMovementId);
```

The snippet assumes unit/precision/reference validation and authorized context already performed. The implemented factory creates exactly two equal/opposite lines. Do not save/commit between the two balance changes. Guard both locations in sorted order using Day 03's reference guard.

**EF count-posting fragment — after permission/state validation:**

```csharp
if (!balance.RowVersion.SequenceEqual(count.SnapshotRowVersion))
    throw new DomainRuleException("StaleSnapshot");

var delta = count.CountedQuantity - count.SnapshotQuantity;
if (delta != 0m)
    balance.ApplyDelta(delta, item.UnitCode, clock.UtcNow);

var entry = db.Entry(balance);
entry.Property(x => x.RowVersion).OriginalValue = count.SnapshotRowVersion;
entry.Property(x => x.UpdatedAtUtc).CurrentValue = clock.UtcNow;
entry.Property(x => x.UpdatedAtUtc).IsModified = true;
```

The full transaction must also post nonzero adjustment lines, count state, reviewer, audit and operation receipt. For zero variance, skip the movement but retain the forced balance UPDATE and success audit. The original version predicate, not merely the earlier comparison, closes the concurrent-update gap. Never set RowVersion's current value as if it were an editable counter.

## Physical counting and failure semantics

The operator pauses physical movement for the item/bin, captures the application snapshot, counts and submits. On-screen instructions must explain that the system cannot see unrecorded physical movement. If any ledger posting occurs before review, reject stale posting and recount; do not silently apply the old discrepancy to the current balance.

Direct adjustment is a signed correction with a mandatory reason and independent review. Review rechecks current balance/nonnegative rule; immutable signed delta is the proposed correction, not an overwrite target. Rejection changes proposal state and is audited without a stock movement.

Transfer correction creates a compensating transfer with the original movement ID and reason. Validate original visibility/type/item, current source availability and intended direction. Do not rewrite the old transfer. A repeated submission is idempotent; a deliberate additional transfer is a separate audited operation.

Failure cases: same bin, quantity <=0, inactive bin/item, insufficient source, stale count, self-review, already posted proposal, malformed version and database failure. Each must leave balances/ledger unchanged, except a separately committed authorized rejection outcome where explicitly defined.

## Security, UI and file targets

Warehouse roles transfer and submit counts/proposals. Only Warehouse Manager reviews/posts; compare UserId/employee identity with counter/proposer, not role strings. Keep proposal edit fields locked after submission. Audit reasons as text with output encoding. Unauthorized record IDs reveal no review details.

UI: transfer form with source/destination/current availability; count form showing snapshot time and physical pause instruction; manager review queue showing expected/count/delta/reason; confirmation result and conflict/recount guidance. Never ask the user to calculate a signed count adjustment themselves.

Actual files: Domain `Inventory/StockReviews.cs`; Application `Inventory/ReviewContracts.cs`, `StockReviewService.cs`, `StockReviewPosting.cs`; Infrastructure `Inventory/StockReviewMapping.cs`, `StockReviewStore.cs` and the shared executor/store; Web `StockReviewController`, `StockReviewPages`, stock/review views; SQL `StockReviewSqlTests`. Keep `IStockPostingService` as the only balance writer.

## Ordered work and acceptance

1. Add transfer command/ledger shape and atomicity tests.
2. Add count snapshot/state model and submission UI.
3. Add independent review, stale check, zero variance handling and direct adjustment proposals.
4. Add compensating-transfer link/reason, review/history UI and SQL regression tests.

- [ ] Receipt 100 A, transfer 30 to B, issue 5 B, count 23 B, approve −2: A=70/B=23/total=93.
- [ ] Failure between transfer legs rolls both back; duplicate transfer key posts once.
- [ ] Competing transfers never overspend; deterministic guard order avoids avoidable deadlocks, and deadlock retry is bounded.
- [ ] Stale count rejects even if later movements restore the original quantity.
- [ ] Zero variance creates no zero ledger line and still detects a concurrent update.
- [ ] Self-review, wrong role and changed submitted quantity fail; old ledger is immutable.

Run INT05–07 and prior stock tests. Record raw reports and reconciliation SQL/results, not only UI screenshots.

## UI contract — Reconciliation

## Implementation
- Count and adjustment directories provide visible matching totals, pending-queue links, filter recovery, semantic statuses and native pagination. Counts are scoped existing query results, not a count of independently eligible decisions. Detail permission flags are authoritative.
- Count detail separates immutable snapshot, submitted observation and signed variance from current stock. Lifecycle stages use actual persisted timestamps and distinguish cancellation before submission. The count preview accepts zero, enforces whole EA and at most three decimal places, and calculates variance with exact thousandth-unit BigInt arithmetic.
- Adjustment proposal entry previews the signed change against the current read; detail shows immutable submitted correction, current read and estimated after approval only while submitted. Out-of-range estimates warn without implying a definitive server decision. Rejected/posted records show history instead of a new projection.
- Independent decisions use required native radio inputs and a single confirmation button; missing decision fields are rejected in both MVC endpoints. Stale count approval remains disabled, while fresh GET views retain authorized rejection/cancellation choices. A 409 response retains original reason, key and version and hides mutating forms until reload. Uncertain outcomes retain original retry payload. No automatic overwrites or optimistic posting.
- Confirmed receipts appear only after existing service returns success. The read-only consistency checkpoint displays the four real mismatch counts and an explicit refresh action; clean results do not imply overall release acceptance.
- Shared partials, semantic CSS, progressive JS, native form fallback and accessible status messages. Existing application/domain/infrastructure, CSRF, role constraints, ledger, idempotency and concurrency unchanged. No migrations, seed data or production dependencies.

## Acceptance limits
Static and mocked tests only; actual .NET build, MVC tests, browser/device and SQL acceptance remain pending. Review lists retain existing query scope and separate count/adjustment views; there is no new cross-module approval aggregation. Balance projections are advisory and are not a transaction or reservation. U13 covers maintenance.
