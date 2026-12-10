# Inventory ledger and stock transactions

Current presentation refinement (10 December 2026): required receipt/issue fields precede the advisory balance preview, stock quantities/headers align right with their fixed units, and table row actions remain readable in contained scrolling regions. The stock phone-page overflow is addressed in the shared table container. Posting, recipients, operation keys, CSRF, ledger ordering and transaction contracts are unchanged. See [current form/table contract](../design-system/forms.md) and [audit evidence](../release/checkpoint07-form-table-audit.md).

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: B03 built and checked offline; G03 / INT01–INT04 SQL execution DEFERRED to Day09.** See actual evidence (historical reference excluded). Requirements: FR-16–17, FR-21–23, FR-45; NFR-01–03. Security: S04–07, S09, S11. Outcome: stock can be received/issued once, with balances and immutable history agreeing.

## Entry conditions and boundaries

B01/B02 are build-ready; synthetic quantity items/bins and production mappings exist. G01/G02 SQL acceptance is deferred. Implement the shared posting/idempotency infrastructure here before later modules reuse it. Consumables have employee OR department recipients, no asset custody, reservations or unit conversions. Opening balances use receipt commands. Transfers/counts follow tomorrow.

## Decisions

| ID | Decision and reason | Consequence |
|---|---|---|
| D03-01 | Signed movement ledger is authoritative; StockBalance is a transactional projection | Every delta has a movement; reconciliation detects projection defects |
| D03-02 | Decimal(18,3), fixed catalog unit; available equals on-hand | Fractional units only where the unit permits; no floating point or reservation fields |
| D03-03 | Persistent idempotency scoped by actor + operation + key with canonical payload hash | Same retry returns same reference; changed payload cannot hijack a prior operation |
| D03-04 | One EF context/SQL transaction for balance, movement, audit and operation receipt | No independent SaveChanges/commit in nested services |
| D03-05 | Small-pilot master guard uses transaction-held locks on referenced catalog/bin rows | Serializes operations sharing those parents; explicit tradeoff for deactivation integrity |
| D03-06 | 15 November: posting orchestration lives in Application; SQL store, executor and shared reference guard live in Infrastructure | Keeps authorization/use cases independent of EF; actual files are recorded in evidence |
| D03-07 | SHA256 of a fixed-order versioned JSON string array; trimmed text, invariant decimal/date and GUID formats | Prevents separator ambiguity and culture/scale-dependent retries; actor/operation/key remain separate receipt scope |
| D03-08 | One reservation flush inside the outer serializable transaction, then one final save/commit; one fresh-context winner read on expected conflict | No blind mutation retry or committed pending receipt; caller retries the same key on an unresolved conflict |
| D03-09 | Preserve exact rejected numeric input and the original key; uncertain outcomes return a 503 retry form without another database query | No silent rounding or regenerated key; the final commit outcome still requires real SQL evidence |
| D03-10 | Mobile content scrolls above a navigation row that occupies layout space; keep print layout separate | Avoids navigation covering controls; native textarea caret is visible, with manual scrolling sometimes needed for the whole box |
| D03-11 | Sort/filter database entities before constructing positional display records | EF SQL-generation regression test runs offline; actual SQL execution still waits for Day09 |

## Transaction and data diagrams

```mermaid
sequenceDiagram
    actor Operator
    participant Web
    participant Executor
    participant Posting
    participant SQL
    Operator->>Web: POST receive/issue with token and operation key
    Web->>Executor: Validated command and current actor
    Executor->>SQL: Begin transaction and insert unique operation receipt
    Executor->>Posting: Apply authorized command
    Posting->>SQL: Guard references and load balance with rowversion
    Posting->>SQL: Update balance and insert signed movement and audit
    Executor->>SQL: Complete receipt and commit
    Executor-->>Web: Stable result reference
    Web-->>Operator: Redirect to transaction detail
```

```mermaid
erDiagram
    StockMovement ||--|{ StockMovementLine : records
    CatalogItem ||--o{ StockBalance : projects
    StorageLocation ||--o{ StockBalance : holds
    OperationReceipt ||--o| StockMovement : deduplicates
    StockMovement {
        guid ActorId
        string Type
        datetime PostedAtUtc
        string Reference
    }
    StockMovementLine {
        guid ItemId
        guid LocationId
        decimal SignedQuantity
    }
```

## Schema and command contracts

Migration `StockLedgerAndOperationReceipts`: StockBalance unique (CatalogItemId, StorageLocationId), Quantity >=0, rowversion; immutable StockMovement/Line; OperationReceipt unique (ActorId, OperationName, Key). Set quantity precision explicitly. Movement issue requires exactly one recipient; receipt requires neither. Reject zero lines; header Type controls sign/line shape at the application boundary.

**SQL constraints — migration design example:**

```sql
CREATE UNIQUE INDEX UX_StockBalance_Item_Location
ON dbo.StockBalances (CatalogItemId, StorageLocationId);

ALTER TABLE dbo.StockBalances ADD CONSTRAINT CK_StockBalance_Nonnegative
CHECK (Quantity >= 0);

CREATE UNIQUE INDEX UX_OperationReceipt_Actor_Operation_Key
ON dbo.OperationReceipts (ActorId, OperationName, [Key]);
```

Create these with the migration; do not run again if EF already generated the equivalent. Constraint/index names are part of the error-mapping contract. Map only known constraint violations to safe conflicts; other database failures remain errors.

**Application contracts:**

```csharp
public sealed record ReceiveStockCommand(
    Guid ItemId, Guid LocationId, decimal Quantity,
    string Reference, DateOnly BusinessDate, Guid OperationKey);

public sealed record IssueStockCommand(
    Guid ItemId, Guid LocationId, decimal Quantity,
    Guid? RecipientEmployeeId, Guid? RecipientDepartmentId,
    string Reason, Guid OperationKey);

public sealed record PostedOperation(Guid MovementId, decimal NewBalance);
```

No actor or posting timestamp is accepted from the client. A replay returns the saved result, whose balance reflects the original posting, not today's live balance. Display live balance separately if needed.

**Domain method sketch for balance arithmetic:**

```csharp
public void ApplyDelta(decimal delta)
{
    if (delta == 0m || decimal.Round(delta, 3) != delta)
        throw new RuleException("InvalidQuantity");

    var next = checked(Quantity + delta);
    if (next < 0m)
        throw new DomainRuleException("InsufficientStock");
    if (next > 999999999999999.999m)
        throw new DomainRuleException("QuantityOutOfRange");

    Quantity = next;
}
```

`DomainRuleException` is a project type to implement. Validate positive user quantity, unit divisibility and catalog tracking type before deriving the signed delta. Decimal overflow must become a safe validation error, not an uncaught user-visible stack trace.

## Posting and replay algorithm

```text
require current warehouse posting permission and active employee
normalize/validate command; compute versioned canonical payload hash
look up actor + operation + key; authorize result visibility before replay
if same hash and completed: return saved result
if different hash: Conflict
within one transaction:
    reserve unique operation receipt (not independently committed)
    guard active catalog/location and validate recipient
    get/create zero balance race-safely
    apply signed delta using loaded rowversion
    insert movement/line + success audit
    complete operation receipt with stable result
    commit
on known duplicate-key race:
    roll back; fresh context reads winner; compare hash; bounded retry if needed
on rowversion/insufficient stock/failure:
    roll back everything; return conflict/validation or safe service error
```

For D03-05, Infrastructure acquires referenced master rows using parameterized `SELECT ... WITH (UPDLOCK, HOLDLOCK)` in the shared fixed order: category, catalog item, warehouse, location; sorted distinct GUIDs within each group, inside the posting transaction. Posting takes the item/location subset; active category/warehouse and recipient reads remain protected by the serializable transaction. Master edits/deactivation acquire the same parent guards before checking dependents. Add the guard to Day 02 registration/deactivation paths. Locks release on commit/rollback. This intentionally limits same-item parallelism; reevaluate after measuring pilot performance rather than mixing incompatible locking schemes.

Zero-balance creation relies on a unique pair index, not “if missing then insert” alone. Handle a competing first creation by rolling back/reloading/retrying the entire unit safely. SQL rowversion and nonnegative check remain mandatory even with guards. If SQL execution retries are enabled, retry the full transaction with fresh context and unchanged operation key; never rerun only the balance increment after an unknown commit.

## Security, UI and files

Warehouse Manager/Operator can post. Other roles cannot mutate balances. POST forms retain the same key across retry/validation redisplay; a new deliberate transaction receives a new key. CSRF is independent of idempotency. Provide receipt/issue forms, balance list, transaction detail and clear insufficient-stock/conflict feedback. Show recipients using only necessary employee identifiers.

Actual files: `Domain/Inventory/StockModels.cs`; Application `Inventory/Contracts.cs` and `StockService.cs` (including StockPostingService); Infrastructure `Inventory/StockMapping.cs`, `SqlStockStore.cs`, `StockReadQueries.cs`, `IdempotentExecutor.cs`, `ReferenceGuard.cs`; Web `StockController`, `Presentation/StockPresentation.cs` and stock views; `StockSqlTests` for deferred SQL execution. Only the posting service changes balances. Runtime principal cannot update/delete ledger or audit rows.

## Build order and acceptance

1. Add mappings/migration, constraints and reference guard; retrofit master-data guarding.
2. Implement canonical hashing/result storage and full transaction executor with replay tests.
3. Implement receipt/issue commands, audit and UI; use no direct balance edit endpoint.
4. Run INT01–04 plus unauthorized and unit/precision tests against SQL Server.

- [ ] Receive 100, issue 5: balance 95, ledger +100/−5, correct actor/recipient.
- [ ] Replayed key produces one movement; changed payload fails; lost-response retry is safe.
- [ ] Two issues of 7 against 10: one success, final 3; neither duplicate posting nor negative stock.
- [ ] Injected failure before audit/receipt completion leaves no partial effects; retry succeeds.
- [ ] Concurrent first receipt creates one balance row; ledger reconciles after every case.
- [ ] Wrong role, two recipients, inactive item/location and fractional whole-unit quantity fail without writes.

Race harness uses independent contexts/connections and synchronizes entry before transaction guards. Do not insert a barrier after a lock that deliberately prevents the other participant reaching it. Test both executor races and database constraints directly on the isolated test database.

## UI contract — Stock Transactions

## Scope
- The existing receipt/issue editor now displays the selected item, location and fixed unit, followed by a live before/change/estimated-after component immediately below the quantity. Transfer displays both source and destination legs using the same component. The destination is loaded independently via `GET /stock/balance-preview?itemId=...&locationId=...`; this delegates to `IStockService.TargetAsync`, which requires stock posting permission and MFA. Response caching is disabled. No stock is changed by this request.
- Preview arithmetic uses integer thousandths (`BigInt`), including the domain maximum 999999999999999.999, not floating-point numbers. EA requires whole units. Insufficient source stock and projected overflow are warnings; the source snapshot can become stale, and only the existing server-side command and ledger transaction determine the actual result. Changing destination cancels the previous request and clears its result; outdated responses are ignored. A failed fetch exposes manual refresh; native POST remains available.
- Issue recipients use an explicit employee/department selection. The inactive input is hidden and disabled for submission, retaining its local value if switched back. Existing invalid dual selections remain visible until an explicit choice. Without JavaScript both native selectors remain and the server enforces exclusivity. Recipient and destination errors use linked field/group messages.
- Existing stock movement detail shows immutable before, signed change and after values for each persisted leg, separately from the current balance. Recovery pages distinguish rejection from unknown outcomes; exact hidden payloads and operation keys remain unchanged. Linked transfer selection preserves the original movement identifier and destination.
- Added responsive transaction styling using existing tokens and touch sizing. No new library, database migration, data or business-layer change. U12 covers physical counts, adjustments and reconciliation; their business flows remain unchanged.

## Acceptance and limitations
Source and destination reads are not an atomic snapshot; amounts are estimates, not a reservation or promise of eligibility. Existing 500-record lookup limit remains. Native forms work without JavaScript, but live previews and recipient enhancement require JavaScript. Browser, .NET compilation, MVC test execution, actual SQL concurrency and device accessibility acceptance are still pending. See U11 evidence (historical reference excluded).
