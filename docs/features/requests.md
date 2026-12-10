# Equipment requests and approvals

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: B05 BUILD-READY, 15 November 2026; 260 total offline tests pass. G05 SQL acceptance DEFERRED to Day09.** See actual implementation evidence (archived: `docs/archive/revision6/evidence/day-05.md`). Requirements: FR-25–26, FR-33, FR-45; NFR-01–03, NFR-06, NFR-09. Security: S03–07, S11. Outcome: one employee can request one asset and only the correct independent manager can decide.

## Entry conditions and scope

Follow B01–B04 in sequence; full SQL acceptance is deferred to Day09. Reuse current identity/department facts, assets, audit and Day 03 idempotency. This is permission to use a specific asset for stated dates, not a reservation or physical checkout. No multi-level approval, kit quantities or substitutions. Actual checkout is Day 06.

## Decisions

| ID | Decision and rationale | Consequence |
|---|---|---|
| D05-01 | One request names one AssetId | A different asset requires cancellation/new approval; no silent substitution |
| D05-02 | Freeze requester, department, asset, purpose and dates at submission | Draft is editable; Submitted/Approved are not; preserve exactly what was approved |
| D05-03 | Current department manager plus no self-approval | Multiple roles never bypass identity comparison; alternate manager required |
| D05-04 | No reservation at approval | UI says availability is checked at issue; competing approved requests are allowed |
| D05-05 | Request rowversion mediates all state transitions | Approve/cancel and later issue/cancel races have a single winner |
| D05-06 | Request operation results carry Kind=Request, ID and null Balance | Shared receipt/executor supports non-stock commands without fabricated quantities; Movement/Count/Adjustment retain required balances |
| D05-07 | Reload active linked employee, account and department in the transaction; scope from live membership | Form ownership/department/state/role fields have no authority; submitted department history stays fixed after a move |
| D05-08 | Drafts and cancelled unsubmitted requests remain owner-only even for warehouse/auditor roles | Global/department scope starts only when SubmittedAtUtc is present; scope precedes count/detail projection |
| D05-09 | Unique RequestId decision plus composite FK (RequestId,RequesterEmployeeId) to the actual request | SQL independence CHECK cannot be bypassed by inventing another requester; immutable decision has INSERT/SELECT runtime rights only |
| D05-10 | Explicit minute-precision Dhaka input; UTC persistence/hash | Reject timezone suffixes and reversed dates; expired drafts may be edited, expired submissions/approvals fail, expired pending requests may be rejected |
| D05-11 | Approval is a decision on frozen facts, without changing asset service status or custody | No reservation or allocation; Day06 rechecks active asset/catalog, service/custody, dates and current requester department before issue |
| D05-12 | Native paginated asset search and explicit save/review/submit; search reloads the editor | Search before entering unsaved values, with visible save-first guidance; no browser storage or JavaScript draft persistence |
| D05-13 | Serializable transaction and parameterized update/hold locks, with expected request version | Deadlocks become safe Conflict responses; no automatic force/retry mutation, same key can recover a committed winner |

## State and authorization diagrams

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Submitted: requester submits
    Draft --> Cancelled: requester cancels
    Submitted --> Approved: authorized different manager
    Submitted --> Rejected: reason recorded
    Submitted --> Cancelled: requester cancels
    Approved --> Cancelled: before checkout
    Approved --> Issued: Day 06 checkout
    Issued --> Returned: Day 06 inspected return
    Returned --> Closed: same return transaction
```

```mermaid
flowchart TD
    Cmd[Decision command] --> Active[Current active actor and employee]
    Active --> Role[Requests.Decide permission and MFA]
    Role --> Dept[Matches submitted department]
    Dept --> Other[Actor is not requester]
    Other --> State[Submitted and expected version]
    State --> Tx[Decision plus state plus audit plus receipt]
    Tx --> Commit[Commit once]
```

Every failed check exits before mutation. Approval email/notifications are outside scope; status appears on the request/queue screens.

## Data and API design

Prepared migration `20261115171159_EquipmentRequestsAndDecisions` (not applied): EquipmentRequest fields include RequesterEmployeeId, nullable DepartmentIdAtSubmission until submission, AssetId, Purpose (max500), RequiredFromUtc, ExpectedReturnUtc, state and rowversion. Dates must satisfy due > start. ApprovalDecision contains RequestId, RequesterEmployeeId, ReviewerEmployeeId, ActorUserId, Approved, Reason and DecidedAtUtc; unique RequestId supports a single-stage immutable decision. Index department/state/created and requester/created time. Composite owner FK and independent-review CHECK complement application authorization; they do not establish manager role/department authority by themselves.

Implemented Application API in `EquipmentOperations/Requests`: `IRequestService.SaveAsync(SaveDraftCommand)` and `SubmitAsync/DecideAsync/CancelAsync(RequestActionCommand)`, plus `ListAsync`, `DetailsAsync`, `AssetsAsync` and `AssetAsync`. These are the SaveDraft, SubmitRequest, DecideRequest and CancelRequest use cases. All mutations use operation keys; edits/transitions use expected rowversion. The server supplies requester from the current linked employee and department at submission; narrow Web input models do not bind submitted ownership/role/state.

**Policy/domain boundary sketch:**

```csharp
private static void Reviewer(EquipmentRequest request, RequestScope scope)
{
    if (scope.DepartmentId != request.DepartmentIdAtSubmission)
        throw new RuleException("NotFound");
    if (scope.EmployeeId == request.RequesterEmployeeId)
        throw new RuleException("SelfApprovalForbidden");
}
```

The implementation uses the existing safe `RuleException`. `RequestService.Context` first requires current read/create/decision permissions, MFA for decisions/privileged writers and a current active employee/account/department link. It reloads these facts within the transaction as well. `Reviewer` then enforces record scope and independent identity. Domain has no dependency on ActorContext.

**Domain transition sketch:**

```csharp
public void Decide(bool approve, DateTimeOffset now)
{
    if (State != RequestState.Submitted)
        throw new RuleException("InvalidRequestState");
    if (approve && ExpectedReturnUtc <= now)
        throw new RuleException("RequestExpired");
    State = approve ? RequestState.Approved : RequestState.Rejected;
    DecidedAtUtc = now;
    UpdatedAtUtc = now;
}
```

The full operation loads a scoped request, sets EF original RowVersion from the submitted expected version, runs policy/domain checks, inserts ApprovalDecision and audit and completes the operation receipt in one transaction. Catch unique decision/version conflicts as a safe conflict with no partial audit/decision.

Store instants in UTC. Parse date/time form fields explicitly as Asia/Dhaka local times before conversion; do not infer the execution server timezone. Display the selected time zone near inputs and due times. Reject due <= start and expired submissions; future start is permitted, with checkout blocked before the start on Day 06.

## Security and race design

Employee sees Own requests; Department Manager sees own plus submitted-department scope; warehouse roles see operational pilot requests; Auditor reads authorized global reports. Admin alone has no approval power. Queries must apply scope before lookup/counting. A manager's role is not evidence they manage a different department.

Only requester cancels Draft/Submitted/Approved. After Issued, cancellation fails; a physical return is required. If requester changes department, original submission history remains; checkout requires a replacement approved under the new department. Preserve review history without allowing the new department to inherit historical approval authority automatically.

Use operation key and unique decision together: retry same decision returns its result; a different keyed second decision fails state/unique checks. Concurrent cancellation and approval both update the request row, so only one can commit. Never catch a conflict and retry with “force approved.” Include CSRF, overposting and fake requester/department tests.

## UI and file targets

Screens: own requests list; draft form with eligible/searchable assets and advisory status; detail with immutable submitted data/timeline; manager queue; approve/reject controls with rejection reason; cancellation confirmation. Differentiate “Approved — awaiting issue” from “Issued.” Return 404 for out-of-scope IDs.

Targets: Domain `EquipmentOperations/EquipmentRequest.cs`, `ApprovalDecision.cs`; Application `EquipmentOperations/Requests/` commands/query projections and policy; Infrastructure mappings/migration; Web `RequestsController`, views and narrow input models; domain/state, SQL race and Web scope tests. Do not expose generic `UpdateRequestState` to callers.

## Ordered work and acceptance

1. Implement request state model and database constraints, including boundary dates.
2. Build scoped draft/submit/query paths and read projections.
3. Add decide/cancel commands with shared idempotency/transactions and role/object rules.
4. Complete request/queue/detail UI and test every denied transition.

- [x] Offline: employee saves/submits a camera request with purpose/dates; frozen values survive synthetic reload. Real persistence remains G05.
- [x] Offline: correct independent manager approves/rejects; other department/requester/forged ownership cannot bypass scope.
- [x] Offline: another employee cannot edit a draft; submitted facts and immutable decision history are guarded.
- [x] Offline: same-key replay returns one decision; changed payload/new-key stale second decision fails. SQL uniqueness/races remain G05.
- [ ] Day09 G05: concurrent approve/cancel on SQL yields Approved+one decision or Cancelled+no decision. Synthetic orchestration scenario passes; engine proof is not yet available.
- [x] Offline: explicit Dhaka/UTC round-trip, suffix rejection, expired/reversed interval rules pass.
- [x] Synthetic UI: no reservation promise; manager's own request has no approval controls; direct self-review is denied.

## UI contract — Approvals

Source implementation on U08; runtime acceptance pending.

- Existing `/requests/queue` is the department approval workspace. Counts reflect the authorized server query; current newest-created-first ordering and pagination are retained. Own requests remain excluded. No bulk decisions or cross-module approval aggregator is introduced.
- Request details show a timestamp-derived progression, stopping at rejected or cancelled branches; approval does not reserve equipment. Schedule, duration, purpose, requester and submission department precede the decision form. Actual event history remains separate.
- Review uses a native required radio group (`Approve=true/false`) with no default, then an explicit confirm button. Progressive JS changes the label, button tone and reason requirement; without JS, the server still requires rejection reasons. Existing command contracts, authorization, version and operation key remain authoritative.
- Confirmed commands set a record-specific one-time TempData receipt after service success. The displayed state is always retrieved from the current authorized record, not inferred from the receipt.
- Failed decisions retain input. A 409 blocks new mutation controls and displays the original intent and reload action. Unknown-outcome retries retain the original command without a follow-up lookup or new key. No optimistic updates.
- U09 is limited to equipment requests. Physical-count and adjustment review redesign is U12; custody redesign is U10. No new dependencies, migrations or data.

Acceptance: compile and run the existing .NET tests plus two new RequestWorkflowTests; test all eight states, no-JS form submissions, keyboard and screen reader behavior, rejection validation, stale decisions, safe retry, role scoping, narrow viewports and actual SQL concurrency/idempotency before release.
