# NIAWMS MVP technical blueprint

Shared design baseline, not current implementation evidence. See [actual status](../IMPLEMENTATION_STATUS.md), [security](../security/MVP_SECURITY_PLAN.md) and [acceptance](../release/MVP_ACCEPTANCE_AND_LAUNCH.md).

The [feature specifications](../features/README.md) refine this shared blueprint with detailed contracts, diagrams, examples and acceptance criteria. Keep them synchronized when a design decision changes.

## 1. Technology and architectural decisions

**Execution:** complete the locked Release build and offline tests, then follow the [SQL integration guide](../operations/sql-integration.md) and required recovery/UAT gates. Test-only synthetic adapters may exercise application/UI behavior; production has no fake-authentication/storage fallback. Offline results do not close SQL or launch gates.

| Area | Pilot decision | Reason / constraint |
|---|---|---|
| Runtime | .NET 10 LTS, C#, ASP.NET Core MVC/Razor | Retains proposed stack; pin a currently serviced SDK/patch on Day 1 |
| UI | Razor views and local responsive CSS; minimal JavaScript when needed | Day 01 uses no Bootstrap dependency; one deployment/authentication boundary |
| Database | Supported SQL Server; EF Core 10 compatible provider | SQL transactions, constraints, rowversion and filtered indexes |
| Identity | ASP.NET Core Identity with cookies and TOTP MFA for privileged roles | Managed accounts, framework hashing/token handling; no custom JWT scheme |
| Structure | Modular monolith, four production projects | Clear responsibilities without microservices or elaborate infrastructure |
| Testing | xUnit; SQL integration tests; browser smoke/E2E | Behavior and real persistence semantics are release evidence |
| QR | Locally generated labels; native phone/scanner entry | Avoid a custom camera integration; manual tag fallback |
| Background work | None needed for core pilot | Calculate overdue at query time; backups are hosting/DB operations |
| Deployment | One app instance, separate staging/production data/config | Hosting chosen by Day 2; preserve keys and database across app releases |

.NET 10 is an LTS release supported into November 2028. Use the current patch rather than copying a patch number from this plan. [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

No Redis, message broker, generic repository-per-table, workflow engine, microservices, AI service or CQRS framework is required. Use feature-specific application services and explicit interfaces where they protect a real boundary.

## 2. Dependency and deployment layout

```mermaid
flowchart LR
    Browser[Employee / warehouse browser] -->|HTTPS + cookie + anti-forgery| Web[MVC / Razor]
    Web --> App[Application use cases and authorization]
    App --> Domain[Domain rules and state transitions]
    Infra[Infrastructure adapters] --> App
    Infra --> Domain
    Web -. composition root .-> Infra
    Infra --> SQL[(SQL Server)]
    SQL --> Backup[Protected backup destination]
```

The Web project's startup may reference Infrastructure to register adapters. Controllers and views must use Application contracts, not DbContext. Domain has no dependency on EF, ASP.NET or Identity. Application depends on Domain and abstractions. Infrastructure implements those abstractions and owns EF mappings. One scoped DbContext and transaction coordinator spans cross-module operations; module code does not create independent commits.

```text
NIAWMS.sln
global.json
Directory.Packages.props
src/
  NIAWMS.Domain/
    Catalog/ Assets/ Inventory/ EquipmentOperations/ Maintenance/ Common/
  NIAWMS.Application/
    Identity/ Catalog/ Assets/ Inventory/ EquipmentOperations/
    Maintenance/ Reporting/ Abstractions/
  NIAWMS.Infrastructure/
    Persistence/Configurations/ Persistence/Migrations/ Identity/ Import/
  NIAWMS.Web/
    Controllers/ Views/ ViewModels/ Authorization/ wwwroot/
tests/
  NIAWMS.Domain.Tests/
  NIAWMS.Application.Tests/
  NIAWMS.Integration.Tests/
  NIAWMS.Web.Tests/
scripts/
  validate.ps1
  publish.ps1
docs/
  evidence/ operations/ data/
```

Use one solution filename consistently; if the SDK creates `.slnx`, explicitly choose `.sln` or update all scripts together. The structure above is a build target, not a claim these files already exist.

## 3. Module ownership and contracts

| Module | Owns | Public application operations / queries |
|---|---|---|
| Identity / Organization | Accounts, roles, employees, departments | ManageAccount, DisableAccount, ChangeRoles, ResolveActorScope |
| Catalog / Assets | Items, categories, locations, asset identity and service state | RegisterAsset, EditAsset, ResolveAssetTag, SetServiceState, AssetRegister |
| Inventory | Balances, ledger, counts, adjustments | ReceiveStock, IssueStock, TransferStock, SubmitCount, ReviewAndPostCount, ReviewAndPostAdjustment |
| Equipment | Requests, decisions, checkout, custody, return | SubmitRequest, DecideRequest, CancelRequest, CheckoutAsset, ReturnAsset |
| Maintenance | Fault tickets, service/inspection records | ReportFault, RecordInspection, CloseFault, ClearForService |
| Reporting / Audit | Scoped query projections; append-only audit persistence | Dashboard, Assignments, Overdue, Movements, AssetHistory, AuditHistory |

Equipment checkout asks Assets to validate/change its concurrency-controlled record inside the same unit of work. A damaged return invokes Maintenance within that transaction. Reporting may perform read-only joins through Infrastructure query adapters, always with explicit scope; it never writes another module's data.

Suggested cross-cutting interfaces: `ICurrentActor`, `IClock`, `IUnitOfWork`, `IIdempotentExecutor`, `IAuditWriter`, and focused persistence/query contracts. Prefer a single straightforward implementation to a dependency injection abstraction for every class.

## 4. Physical data model

Use stable GUID identifiers for URLs/relations, SQL `datetimeoffset` normalized to UTC for events, and `decimal(18,3)` for stock quantities. A fixed `UnitCode` determines whether fractional quantities are permitted. Never use float for stock. Show dates in Asia/Dhaka; capture local input with an explicit timezone conversion. Keep both business reference date and actual posting timestamp; users cannot rewrite the server posting time.

Mutable business aggregates have SQL `rowversion` and `UpdatedAtUtc`. Operations that must contend on a row without changing its business fields explicitly mark UpdatedAtUtc as modified, forcing a SQL UPDATE with the original rowversion predicate. Merely reading a row or changing a navigation collection does not advance its rowversion. Normalize codes/tags with trimming and a consistent case policy before storage, with unique indexes on normalized values. Deactivate referenced master records instead of cascading deletes. Foreign keys should restrict deletion of operational history.

| Table / aggregate | Minimum fields beyond Id | Required indexes / rules |
|---|---|---|
| Identity tables | Framework user/role/token fields; IsActive; MustChangePassword; AuthorizationVersion | Framework unique identities; managed provisioning only |
| Department | Code, Name, IsActive | Unique normalized Code |
| Employee | EmployeeCode, DisplayName, DepartmentId, optional UserId, IsActive | Unique EmployeeCode; filtered unique non-null UserId; minimal personal data |
| Category | Code, Name, IsActive | Unique Code |
| CatalogItem | Code, Name, CategoryId, TrackingType, UnitCode, IsActive, RowVersion | Unique normalized Code; tracking type locked once referenced |
| Warehouse / StorageLocation | Code, Name, WarehouseId for location, IsActive | Unique warehouse code and (WarehouseId, location code) |
| Asset | AssetTag, CatalogItemId, SerialNumber?, Make, Model, Condition, ServiceStatus, LastStorageLocationId, IsActive, RowVersion | Unique normalized tag; serialized catalog required; serial number optional, not universally unique |
| StockBalance | CatalogItemId, StorageLocationId, Quantity, RowVersion | Unique (item, location); CHECK Quantity >= 0 |
| StockMovement | Type, ActorId, PostedAtUtc, Reference, Reason?, RecipientEmployeeId?, RecipientDepartmentId?, RelatedMovementId?, CountId?, AdjustmentId?, OperationReceiptId | Immutable once inserted; issue has exactly one valid recipient; index (PostedAtUtc, Id) |
| StockMovementLine | MovementId, CatalogItemId, StorageLocationId, SignedQuantity | Nonzero signed quantity; index (item, location, MovementId); transfer has two equal/opposite legs |
| InventoryCount | ItemId, LocationId, SnapshotQuantity, SnapshotRowVersion, CountedQuantity, CounterId, CountedAtUtc, State, ReviewerId?, Reason, RowVersion | Nonnegative count; different counter/reviewer; one posting per count |
| AdjustmentProposal | ItemId, LocationId, SignedDelta, Reason, RelatedMovementId?, ProposerId, State, ReviewerId?, RowVersion | Nonzero delta; different proposer/reviewer; one posting per proposal |
| EquipmentRequest | RequesterEmployeeId, DepartmentIdAtSubmission, AssetId, Purpose, RequiredFromUtc, ExpectedReturnUtc, State, RowVersion | Due > start; index (department, state); asset immutable after submission |
| ApprovalDecision | RequestId, ActorId, Decision, Reason?, DecidedAtUtc | Unique RequestId for single-stage pilot; append-only |
| Checkout | RequestId, IssuedById, IssuedAtUtc, ExpectedReturnUtc, ConditionOut | Unique RequestId; server timestamp |
| AssetCustody | CheckoutId, AssetId, EmployeeId, OpenedAtUtc, ClosedAtUtc?, RowVersion | Unique CheckoutId; unique AssetId WHERE ClosedAtUtc IS NULL |
| ReturnRecord | CustodyId, ReceivedById, ReturnedAtUtc, ConditionIn, MissingComponents, ReceivingLocationId, InspectionOutcome | Unique CustodyId; record physical receipt and inspection together |
| MaintenanceTicket | AssetId, ReportedById, ReportedAtUtc, Description, State, SourceReturnId?, ClosedAtUtc?, RowVersion | Index (AssetId, State); filtered unique non-null SourceReturnId prevents duplicate return-created faults |
| ServiceAction | TicketId, ActorId, AtUtc, ActionType, Notes, InspectionOutcome? | Append-only; closure/clearance records require inspection |
| AuditEvent | ActorId, AtUtc, Action, EntityType, EntityId, Outcome, Reason?, CorrelationId, redacted change summary | Insert/read only for app principal; indexes by entity/time and actor/time |
| OperationReceipt | ActorId, OperationName, Key, RequestHash, ResultType, ResultId, CompletedAtUtc | Unique (ActorId, OperationName, Key); retain alongside business transactions |
| ImportBatch / ImportRow | BatchId, FileHash/Digest, SourceSystem, RecordType, SourceKey, RowHash, completion/counts, ResultId/Kind/Balance, OperationReceiptId | Unique (SourceSystem, RecordType, SourceKey); successful row provenance commits with its business effects |

Cross-table conditions such as tracking type are application invariants checked inside the transaction; row-level conditions and uniqueness also belong in SQL. Do not claim a foreign key alone enforces tracking type. Pilot master-data editing must prohibit changing tracking type once an asset, balance, request or movement references the item.

Reject asset deactivation while custody is open; reject location deactivation while it holds stock or active stored assets. Catalog deactivation blocks new operational use while retaining all referenced records. Implement these checks together with concurrent-operation protection: operational transactions must lock/revalidate the relevant active master rows through commit, or master edits must contend through an equivalent shared version update. A preflight active check outside the transaction is insufficient. Keep these transactions short and use consistent lock order.

Day02 introduced parameterized transaction-held `UPDLOCK, HOLDLOCK` reads. Day03 now implements the shared `IReferenceGuard` in Infrastructure and delegates `ICatalogStore.GuardAsync` to it: category, catalog item, warehouse, storage location, sorted distinct GUIDs within each group. Quantity postings use its item/location subset and serializable active-parent/recipient checks. Operational writers and master edits/deactivation must use the same convention. This serializes operations sharing parent rows; preserve rowversion/constraints and measure the throughput tradeoff during SQL integration. Changes require coordinated caller/concurrency-test updates.

Asset's last storage location is not its current physical bin while checked out. Display “With employee X; last storage location Y.” A return requires a receiving bin.

```mermaid
erDiagram
    Department ||--o{ Employee : contains
    CatalogItem ||--o{ Asset : describes
    CatalogItem ||--o{ StockBalance : balances
    StorageLocation ||--o{ StockBalance : holds
    StockMovement ||--|{ StockMovementLine : posts
    Employee ||--o{ EquipmentRequest : requests
    Asset ||--o{ EquipmentRequest : requested
    EquipmentRequest ||--o| ApprovalDecision : decided
    EquipmentRequest ||--o| Checkout : fulfilled
    Checkout ||--|| AssetCustody : establishes
    Asset ||--o{ AssetCustody : custody_history
    AssetCustody ||--o| ReturnRecord : returned
    Asset ||--o{ MaintenanceTicket : faults
    MaintenanceTicket ||--o{ ServiceAction : inspections
```

## 5. State machines and exceptions

### Equipment requests

```text
Draft -> Submitted -> Approved -> Issued -> Returned -> Closed
                  -> Rejected
Draft / Submitted / Approved -> Cancelled
```

Only the requester edits Draft. Submission freezes asset, requester, purpose and dates. The approver must currently manage `DepartmentIdAtSubmission` and must not be the requester. No reopening or editing approved requests; cancel and submit a replacement. Issue requires Approved, an active requester, unchanged department membership since submission, an active catalog/asset, current eligibility and an unexpired due date. Reject issue before RequiredFromUtc. If the requester changes department, cancel/recreate under the new approval route.

Day 6 may record Returned and Closed within one inspected-return transaction, preserving both audit transitions. There is no separate “close request” workflow to build. Request cancellation racing checkout must update the same request rowversion. Failed checkout leaves it Approved.

### Asset state and custody

Represent **service status** separately from custody:

```text
ServiceStatus = InService | Unavailable | UnderMaintenance | Lost | Retired
Custody = zero or one open AssetCustody record
EligibleForCheckout = active item and asset
                      AND ServiceStatus == InService
                      AND no open maintenance tickets
                      AND no open custody
```

UI labels derive from those facts: Available means eligible; Issued means active custody, with a separate maintenance/lost badge when applicable. This avoids losing the custodian when a fault is reported on issued equipment.

Healthy inspected return closes custody and request, updates condition/bin and leaves InService only if already service-eligible with no open fault. Damaged or missing-component return closes custody, creates a fault and holds service status (UnderMaintenance unless Lost/Retired must be preserved). Reporting a fault while issued preserves custody and blocks later issue. Manager clearance requires no active custody, all faults resolved, recorded inspection and no Lost/Retired state.

Lost/Retired are terminal for ordinary issue/return operations. A lost asset's open custody stays visible until its physical return is recorded; that return does not automatically reactivate it. Recovery from Lost/Retired or write-off of unresolved custody is outside the ordinary pilot workflow and requires a later explicit, audited administrative process. Do not add a status dropdown that bypasses these rules.

Day07 implements scoped IMaintenanceService report/note/inspect/close and dedicated manager Clear/Unavailable/Lost/Retire commands, extending the Day06 tables. Notes invalidate the current ticket inspection; closure requires a subsequent Passed inspection and does not clear service. Clearance requires no open custody/faults, a fresh Passed outcome, recorded Good/Fair observed condition and active nonterminal held asset. All writes touch the shared asset version; ticket writes also require ticket version. MaintenanceTicket/MaintenanceAsset operation results carry record ID and null balance.

Fault visibility follows its report-time custody (ReportedCustodyId), source-return custody, reporter ownership or authorized global read. Old assignments do not reveal a later person's unrelated faults. Global Auditor reading is separate from global Warehouse reporting, including combined roles. ServiceAction keeps exactly one ticket/asset anchor and append-only evidence; asset clearance stores its inspection and observed condition. Nullable outcome/closure fields have explicit null-safe CHECKs. Real SQL scope/locking/permissions remain Day09 acceptance work.

### Quantity stock

`on-hand = SUM(StockMovementLine.SignedQuantity)` per item/location. `available = on-hand` because reservations/quarantine quantities are outside this pilot. Explain that relationship in the UI. Opening inventory is a receipt, not a direct balance edit.

Movement types: Receipt (+), Issue (−), Transfer (−source/+destination), Adjustment (signed). A posted movement is immutable. Quantity corrections use reviewed, linked adjustments. Correct a transfer through a compensating transfer linked to the original with a mandatory reason, under the ordinary transfer permission and available-stock checks; post both legs atomically. No “edit balance” screen.

## 6. Transaction, concurrency and idempotency contract

EF Core supports optimistic concurrency tokens, including SQL Server rowversion; handle conflicts explicitly rather than overwriting newer data. [EF Core concurrency guidance](https://learn.microsoft.com/en-us/ef/core/saving/concurrency).

The implementation proposed here uses optimistic rowversion checks plus database constraints and full transaction rollback. A read/check/write without a concurrency token is insufficient.

### All operational mutations

1. Resolve the current active actor, roles and object scope from server-controlled identity data. Validate the command and anti-forgery token at the boundary.
2. Use a client/form operation key, persisted through retries and validation redisplay. Compute a canonical hash of normalized business input, excluding volatile anti-forgery values.
3. Recheck permissions before returning any previous result. Same actor/operation/key with matching hash returns the previous result; same key with changed input gives a conflict.
4. Begin one database transaction. Insert the unique OperationReceipt reservation, read current aggregates, validate state and apply effects. Receipt reservation and result complete in the same transaction; there is no committed half-finished receipt.
5. Save every affected row with concurrency tokens, insert immutable history/audit, finish the OperationReceipt, and commit. If any step fails, roll back all effects.
6. On a unique-key race, roll back, use a fresh context to read the winning receipt and compare hashes. A pending/aborted competitor must not be treated as a successful commit. Use bounded retry or return a retriable conflict.
7. On rowversion/constraint conflict, roll back and show a useful refresh/conflict message. A lost HTTP response is retried with the same key. Never silently “fix” a conflict by weakening stock/custody checks.

Use this for request submit/decide/cancel, receipt/issue/transfer, count/adjustment posting, checkout/return and service transitions. Unique asset tags/request decisions/returns provide additional protection. Idempotency handles the same submission; two separately keyed receipts with the same business reference still need operator review. Do not pretend a key deduplicates every human data-entry mistake.

An explicit transaction is required when multiple saves/operations must commit together. If SQL transient execution retries are enabled, execute the entire transaction inside the configured execution strategy with a fresh context and the same operation key; test unknown-commit retries. [EF Core transaction guidance](https://learn.microsoft.com/en-us/ef/core/saving/transactions).

Day03 stores ResultId/ResultBalance and each movement line’s immutable balance-after snapshot. Day04 adds ResultKind (Movement/Count/Adjustment) and ExecuteResultAsync while retaining the original PostedOperation wrapper. Existing rows default to Movement. Count/proposal commands return their actual record IDs and meaningful snapshot/current balances; zero-variance count posting creates no movement. Day05 extends OperationResult.Balance to nullable and adds ResultKind=Request: request results carry the request ID and a null balance; stock kinds retain their real required balances. SQL CK_Operation_Result enforces this shape and existing rows remain Movement. Request decisions have unique RequestId, a composite foreign key to the actual requester and an independent-review CHECK; the EF guard and runtime permissions protect immutable decisions. Private drafts (including cancelled unsubmitted drafts) stay owner-only; department/global access begins at submission. SQL duplicate/concurrency/deadlock conflicts get one fresh-context winner read, then a same-key retriable conflict if unresolved. An uncertain database acknowledgement renders a same-payload/key retry form; no automatic balance increment retry is enabled.

### Stock posting details

- Provision StockBalance with zero before movements, using a unique (item, location) constraint and handling concurrent first creation. Every posting then updates its rowversion.
- Receipts update balance and insert a positive ledger line. Issues validate positive requested quantity, valid recipient and enough current balance, then subtract with a rowversion check. SQL CHECK Quantity >= 0 is the final row-level guard.
- Transfers reject same source/destination, validate both locations and positive quantity, update source/destination in deterministic key order, and insert both signed legs in one transaction. A conflict on either side rolls back both sides.
- Domain validation checks precision, unit, bounds and active records before arithmetic; reject overflow or fractional units when not allowed.
- On conflict, refresh and require a deliberate retry for changed business conditions. No partial success or silent clipping to available stock.

### Count and adjustment details

The operator physically pauses movement for the selected item/bin, opens a count with snapshot quantity/rowversion, records the quantity and submits. A different warehouse manager reviews the discrepancy and reason. Posting compares the original snapshot rowversion with the current balance and uses that same version as the update concurrency token. If it changed at any time, reject posting and recount; do not apply a stale delta to today's balance.

Delta = counted quantity − snapshot quantity. Post that adjustment and mark the count Posted atomically. A zero variance produces an audited posted count with no zero-value ledger line, but still forces an UpdatedAtUtc update on StockBalance using the snapshot rowversion so a concurrent movement cannot evade the stale-count check. A direct adjustment proposal records a signed delta and reason; manager review validates the current balance and negative-stock rule at posting. Corrections are never performed by updating an old movement.

### Checkout, return and maintenance details

Checkout updates both request and asset rowversions, creates Checkout and open AssetCustody, writes audit and completes idempotency in one transaction. The filtered unique custody index is essential. Force an UpdatedAtUtc UPDATE on the asset even if its ServiceStatus value stays InService, so concurrent maintenance changes conflict.

Day06 implements `ICustodyService` checkout/return and scoped queries, plus `IMaintenanceOperations.StageReturnFaultAsync` with no independent save/commit. Checkout/return results use ResultKind=Custody, custody ID and null Balance; stock kinds retain real balances and Request results remain compatible. Parent reference guards precede asset→request→custody update locks. Request, asset and custody versions come from the explicit confirmation form and are checked against current records; receipt replay preserves the original versions/key.

Checkout snapshots custodian, department and due date from the approved request. Custody uses a composite FK to that checkout and the filtered unique open AssetId index. Return is unique per custody and bound to its asset; a return-origin fault is unique and bound to the same return/asset. Runtime custody updates are limited to ClosedAtUtc; Checkout, ReturnRecord and ServiceAction have insert/read rights without update/delete. Entity guards additionally freeze submitted request/custody/inspection history. These prepared constraints/grants still require Day09 engine evidence.

Custody read scope is Own, current manager department matching the frozen department at issue, or authorized pilot-wide read. Later employee moves do not rewrite old custody. Global basic asset context may state Issued/service-blocked, but names, custody IDs and due dates are projected only within custody scope; manager membership is reloaded for that projection. Asset archiving refuses open custody or faults. An inactive/transferred custodian's equipment can still be physically returned by an authorized warehouse actor.

Return updates custody, asset and request rowversions and inserts the unique ReturnRecord, inspection data and any fault ticket together. Concurrent return attempts cannot close/create twice. Fault creation and clearance always update the asset rowversion in the same transaction as tickets/actions. If a fault conflicts with checkout, retry after refresh: recording the fault after a winning checkout is valid, but must preserve that newly created custody.

## 7. Web surface and input contracts

Use server-rendered GET lists/detail/form routes and POST commands; no state changes through GET. Successful POST uses redirect-after-post. Every command binds a dedicated input model, never an EF entity. Actor, department scope, approval status and role membership come from the server.

| Route family | GET views | POST commands |
|---|---|---|
| `/account`, `/admin/users` | Login, MFA, account list | Login/logout, create/disable/reset, change roles |
| `/catalog`, `/locations`, `/assets` | Search, detail, printable label | Create/edit/deactivate through rules |
| `/stock` | Balances, ledger, receipt/issue/transfer/count forms | Receive, issue, transfer, submit/review count/adjustment |
| `/requests` | Own list, department queue, details | Save draft, submit, decide, cancel |
| `/checkouts`, `/returns` | Scan/tag lookup, custody, return form | Checkout, inspected return |
| `/maintenance` | Faults, ticket/inspection | Report, note, inspect, close/clear |
| `/reports`, `/audit` | Scoped reports and paginated history | None |

Use 400 for malformed/anti-forgery requests, 403 for known forbidden operations, 404 for records outside visible scope, and 409 for state/concurrency conflicts. Browser authentication redirects to login; tests must check that no protected content was returned. Validation errors may redisplay the form with field errors. Never expose SQL errors or stack traces.

QR resolves `/assets/{id}` under the configured application hostname. Login return URLs must be local and validated. QR cannot directly issue/return, contain credentials, or grant authority. A printed tag is not proof of permission.

Bound text fields (for example code/tag 64, name 160, purpose 500, notes 2,000 characters), allowlist sort fields, paginate at 25 with a maximum of 100, and use explicit query limits. Final sizes become EF and server validation constraints together.

## 8. Queries and pilot import

Reports query source transactions, not manually maintained totals. Index tag/code lookups, open custody by employee/due date, requests by department/state, movement lines by item/location and audit by entity/time. Use no-tracking projections for read-only lists. Compute dashboard categories with mutually understandable definitions; show service status and custody separately so overlapping fault/issued categories are not accidentally summed as a partition.

Implemented Day08 import templates: assets and opening-stock, with Make/Model on asset rows and an explicit business date for opening stock. Departments, employees, catalog and locations are prepared through existing authorized screens. See the [loader contract](../data/README.md). Dry-run validates all rows, keys, references, duplicates, quantities and tracking types before any writes. Keep source files outside source control. Require an explicit apply mode and an authorized operator identity; do not invent a web upload endpoint. Apply per row using stable source keys, row hashes, transactions and normal application commands. Record committed rows so interrupted batches can resume. A changed hash for an already imported key is a review conflict, not an automatic overwrite. Reconcile count/sum totals and reject unapproved data before production loading.

The Day 08 operator console authenticates through shared Identity password/lockout/MFA services with securely prompted credentials, never an arbitrary actor-ID argument. Identity/personnel CSV import is not implemented; existing organization/account screens require account-management permission. The two warehouse CSV modes require their corresponding business permissions. Namespace source keys by source system and record type. Stage successful ImportRow provenance inside the same transaction as the business command, so retries across batches/operators cannot duplicate an opening receipt.

## 9. Build and deployment contract

Day 1 creates `scripts/build/validate.ps1`; these are the intended underlying commands after prerequisites and projects exist:

```powershell
dotnet --info
dotnet tool restore
dotnet restore NIAWMS.sln --locked-mode
dotnet build NIAWMS.sln -c Release --no-restore
dotnet test NIAWMS.sln -c Release --no-build --logger trx --results-directory artifacts/test-results
dotnet list NIAWMS.sln package --vulnerable --include-transitive
dotnet publish src/NIAWMS.Web/NIAWMS.Web.csproj -c Release --no-restore -o artifacts/publish
dotnet ef migrations script --idempotent --project src/NIAWMS.Infrastructure --startup-project src/NIAWMS.Web --output artifacts/migrations.sql
```

The initial restore must generate reviewed lockfiles before locked mode is enabled. Pin `dotnet-ef` in a tool manifest. Test database connection comes from an environment/secret store and must target an isolated test database. `validate.ps1` must fail on a command error, failing/missing tests, or unreachable mandatory SQL integration target; not skip tests and report green. Vulnerability output needs severity review, not just a successful command exit. Build artifacts containing data/logs stay outside Git.

Deploy published artifacts with separate runtime and migration database identities. Review/test generated SQL on a fresh database and an earlier-schema staging copy. Do not run production migrations automatically at app startup. [EF Core migration deployment guidance](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying).

Configuration contract: database connection; environment; canonical HTTPS base URL; allowed hosts/trusted proxies; protected persistent data-protection key location; log destination; readiness probe access; operational read-only switch. Secrets come from the approved host secret facility or protected service configuration. Backups are stored separately from the application release directory.

If Windows/IIS is chosen, prepare the supported host, ASP.NET Core hosting bundle, dedicated application pool identity and certificate bindings. Validate the exact runtime/OS combination during implementation. [Microsoft IIS hosting guidance](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0).

No production readiness is established by this blueprint. The [launch checklist](../release/MVP_ACCEPTANCE_AND_LAUNCH.md) requires actual deployed evidence.




