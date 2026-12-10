# Maintenance and asset exceptions

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: B07 BUILD-READY, 16 November 2026; 357 total offline tests pass. G07 / INT12 SQL acceptance DEFERRED to Day09.** See actual evidence (archived: `docs/archive/revision6/evidence/day-07.md`). Requirements: FR-32, FR-35–38, FR-45; NFR-01–03. Security: S04–07, S11. Outcome: faults reliably block issue until a permitted inspection/clearance, without losing custody information.

## Entry conditions and scope

B06 is build-ready, including damaged-return contracts and synthetic tests; G06 SQL acceptance is deferred. Inspect its existing MaintenanceTicket and service contracts; extend them instead of creating a competing fault entity. Implement basic tickets, service notes, inspection, holds and exceptional states. Vendor servicing, maintenance scheduling, costs and automated notifications remain deferred.

Actual B06 handoff: Day06 evidence (archived: `docs/archive/revision6/evidence/day-06.md`). `Domain/Maintenance/MaintenanceTicket.cs` already contains MaintenanceTicket, TicketState (Open/InProgress/Closed), ServiceAction and ReturnInspection kind. `Application/Maintenance/ReturnFaultOperations.cs` contains IMaintenanceOperations (HasOpenFaultsAsync/StageReturnFaultAsync) and IReturnFaultStore; Infrastructure/EquipmentOperations/CustodyMapping configures these tables and return-source uniqueness. Extend these contracts/mappings and append-only guards; do not create duplicate fault tables. Day06 has no report-note-close-clear or exceptional-state HTTP commands yet. ServiceAction currently requires a return inspection; notes without an inspection need an explicit model/constraint extension. Every new fault/closure must coordinate through the same asset touch/version contract.

## Decisions

| ID | Decision | Reason / consequence |
|---|---|---|
| D07-01 | Fault state and custody are independent facts | Reporting damage while issued never silently closes custody |
| D07-02 | Multiple open faults may exist; all must be resolved before clearance | Closing one ticket cannot hide another blocking fault |
| D07-03 | Every ticket creation/closure/clearance contends on Asset rowversion | No side-table-only writes that evade a simultaneous checkout |
| D07-04 | Only Warehouse Manager clears service or marks Lost/Retired | Operator can report and inspect physical returns but cannot bypass maintenance clearance |
| D07-05 | Lost/Retired cannot be revived through ordinary return/clearance | Recovery/write-off is a later explicit process; keep unresolved custody visible |
| D07-06 | Warehouse roles add service notes and record ticket inspections; only manager closes/clears | Employees/department managers report within current custody scope and read authorized history; approval alone gives no service-work authority |
| D07-07 | A note invalidates the ticket's latest passed inspection; closure requires a fresh passed inspection and notes | Append-only inspection history remains; ticket metadata is the current authoritative closure prerequisite, including equal-clock operations |
| D07-08 | Bind each report to its then-current custody, or its source return | Historical assignments do not expose a later person's faults. Reporter retains own report history; department scope follows the associated custody's frozen department |
| D07-09 | Separate global read permission from global fault-report authority | Auditor+Employee/DepartmentManager combinations cannot turn authorized global reading into global writes |
| D07-10 | Dedicated Clear/Unavailable/Lost/Retire commands with expected asset version | Unavailable applies only from InService; Lost/Retired preserve custody and deny ordinary subsequent reactivation/status changes. No generic status input |
| D07-11 | Asset-only service actions share the existing append-only ServiceActions table | Exactly one ticket/asset anchor; clearance records Passed and repaired Good/Fair condition. Nullable inspection is allowed only for non-inspection actions; CHECKs explicitly reject SQL NULL for required outcomes |
| D07-12 | MaintenanceTicket/MaintenanceAsset receipt result kinds carry IDs and null stock balance | Shared transaction/replay supports service operations without stock effects. Existing return-fault staging and prior receipt kinds remain compatible |
| D07-13 | Expected ticket and asset versions on note/inspection/closure; every mutation touches asset | Even same-state/frozen-clock work changes versions; fault/checkout/clearance contend on one aggregate, without force retry |
| D07-14 | Work controls precede long service history; native forms remain usable without JavaScript | Bound history to 50 actions and fault lists to 25 rows. Show visible counts and scoped current custody; retain original key/versions on errors |

## Service and ticket diagrams

```mermaid
stateDiagram-v2
    InService --> UnderMaintenance: fault reported
    InService --> Unavailable: reasoned manager hold
    Unavailable --> UnderMaintenance: fault work
    UnderMaintenance --> InService: manager clearance and inspection
    Unavailable --> InService: manager inspection and clearance
    InService --> Lost: manager decision
    UnderMaintenance --> Retired: manager decision
    InService --> Retired: manager decision
    note right of Lost: Ordinary return preserves status
    note right of Retired: No automatic reactivation
```

```mermaid
sequenceDiagram
    actor Reporter
    participant Maintenance
    participant Assets
    participant SQL
    Reporter->>Maintenance: Report fault with asset ID and key
    Maintenance->>Maintenance: Validate actor and permitted asset scope
    Maintenance->>SQL: Begin shared transaction
    Maintenance->>Assets: Load current service/custody facts
    Maintenance->>SQL: Insert ticket and touch asset version
    Maintenance->>Assets: Hold service and preserve Lost/Retired and custody
    Maintenance->>SQL: Audit, receipt and commit
    Note over Assets,SQL: Concurrent checkout must conflict or see hold
```

The state diagram shows principal transitions, not a generic editable enum. Every transition has a dedicated policy, reason and invariant; transitions not implemented are denied.

## Data and operation contracts

Day 06 introduced ticket ID, asset, reporter/time, description, state, source return and rowversion. Migration `MaintenanceInspectionDetails` adds only missing fields/indexes, not duplicate tables. States: Open, InProgress, Closed. ServiceAction is append-only with ticket, actor/time, action type, notes and inspection outcome. Optional SourceReturnId has a filtered unique index.

Prepared migration **20261115184033_MaintenanceInspectionDetails** (not applied) extends those existing tables. MaintenanceTicket adds ReportedCustodyId, latest inspection metadata, closed-by/time and updated time. Its report custody is bound to the same asset through a composite FK; SourceReturnId remains unique and immutable. ServiceAction now has exactly one nullable TicketId/AssetId anchor, optional Inspection and optional ObservedCondition for clearance. Existing ReturnInspection rows remain valid; new action kinds add report/note/inspection/close/clear/hold/lost/retired. Null-safe shape/closure CHECKs and append-only guards complement command authorization.

Actual API: `IMaintenanceService` in Application/Maintenance/Contracts.cs exposes scoped ListAsync/AssetAsync/TicketAsync, ReportAsync(ReportFaultCommand), NoteAsync/InspectAsync/CloseAsync(FaultWorkCommand), and dedicated ClearAsync/UnavailableAsync/LostAsync/RetireAsync(AssetServiceCommand). All commands include operation keys and expected asset version; ticket work also includes expected ticket version. IMaintenanceOperations remains the Day06 return-fault staging contract in the caller's transaction.

Commands: `ReportFault(AssetId, Description, OperationKey)`; `AddServiceNote(TicketId, Notes, OperationKey)`; `RecordInspection(TicketId, Outcome, Notes, ExpectedRowVersion, OperationKey)`; `CloseFault(...)`; `ClearForService(AssetId, InspectionNotes, ExpectedAssetVersion, OperationKey)`; `SetUnavailable/Lost/Retired(AssetId, Reason, ExpectedAssetVersion, OperationKey)`.

Do not accept reporter/actor/current status from a form. Server applies workflow-specific values. Notes and inspections are new records, not edits to earlier service evidence.

**Domain clearance policy sketch:**

```csharp
public static void RequireClearanceEligibility(
    ServiceStatus status,
    bool hasOpenCustody,
    bool hasOpenFaults,
    bool inspectionPassed)
{
    if (status is ServiceStatus.Lost or ServiceStatus.Retired)
        throw new RuleException("ExceptionalStateRequiresRecovery");
    if (hasOpenCustody || hasOpenFaults || !inspectionPassed)
        throw new RuleException("AssetNotReadyForService");
}
```

Permission and active-asset checks remain Application responsibilities before invoking this domain policy. Facts must be loaded inside the transaction; after checking, touch/update Asset with its original version. Repeated clearance uses operation replay, not a second inspection history entry.

The integrated implementation uses Asset.ClearForService (also validating Good/Fair observed condition and a held service state), MaintenanceTicket.Note/Inspect/Close, and Asset.SetUnavailable/MarkLost/Retire. The snippet above illustrates the eligibility subset; it is not a second implemented API.

**Fault reporting pseudocode:**

```text
resolve fresh actor; enforce fault-report scope
begin idempotent operation
load asset and original version; keep current open custody unchanged
insert ticket and initial ServiceAction
if service status is neither Lost nor Retired: set UnderMaintenance
force asset UpdatedAtUtc update even when already UnderMaintenance
append audit; complete operation receipt; commit
if concurrency conflict: roll back and reload before a deliberate retry
```

A retry after a successful competing checkout may still record the fault: it must preserve the newly opened custody. UI should show “Issued to employee; maintenance hold” rather than falsely claiming the asset is on a shelf.

## Security and exception handling

Warehouse roles can report pilot-wide faults. Employee can report only their own current custody; Department Manager can report within own/department custody. Do not expose a global asset-history lookup through the fault form. Auditor cannot mutate. Only Warehouse Manager closes/clears maintenance and marks exceptional states under this pilot's policy; require MFA.

Inspection notes/outcome required for closure/clearance. Notes may be recorded while equipment is issued; service clearance cannot occur with open custody. Closing tickets does not itself promise availability: the explicit clearance transaction checks all faults, custody and preserved service status. A lost-in-custody asset stays assigned until physical return; a missing asset cannot be “returned” with a manager status edit.

If no actual physical return occurred, do not create ReturnRecord to clear the queue. Administrative write-off/recovery is outside this MVP. Include unresolved lost custody on authorized operational reports with a clear label.

All descriptions/reasons are bounded text, encoded in Razor. Invalid state, wrong scope, missing inspection and stale versions fail without changing asset/ticket/history. Record denied attempts in security logs; successful state changes audit atomically.

## Files, screens and build order

Files: extend Domain `Maintenance/`; Application `Maintenance/` handlers and query DTOs; Infrastructure ticket/service mappings and shared unit-of-work participation; Web `MaintenanceController`, list/detail/inspection/clearance views; SQL race and policy tests.

Screens: scoped report-fault form; open fault list by asset; ticket timeline; add note/inspection; manager close/clear; reasoned unavailable/lost/retired action. Display service state and custodian independently. No public attachment upload.

1. Confirm existing Day 06 fault integration and constraints; add missing state/actions.
2. Implement report/note/inspection/close/clear policies and atomic transactions.
3. Implement exceptional transitions that preserve custody and history.
4. Build scoped UI and extend checkout/return tests against new transitions.

## Acceptance checks

- [x] Offline: faults hold service; an issued asset retains the same custody. Actual SQL issue/fault contention remains INT12.
- [x] Offline: two faults, failed inspection and later service work prevent premature close/clear.
- [x] Offline routes: operator/requester/auditor cannot close/clear/retire; manager cannot clear open custody or unresolved faults.
- [ ] Day09 INT12: independent SQL fault/checkout race and retry preserve winning custody. Prepared, not run.
- [x] Offline: a new fault invalidates old clearance; SQL clearance/fault race is prepared for INT12, not run.
- [x] Offline: Lost/Retired while issued preserves custody and terminal status through healthy physical return.
- [x] Offline: replay/mismatch, stale versions, atomic rollback intent and immutable history pass. Engine proof remains G07.

Run INT12, damaged-return tests and existing custody invariants. Record both SQL facts and user-visible status combinations.

## UI contract — Maintenance

## Scope
- Fault directory: scoped totals, open/all filter context, semantic fault and service badges, existing pagination.
- Asset service workspace: separate service, fault count and custody summaries; direct action anchors and explicit clearance prerequisites with links to relevant records.
- Fault ticket: actual reported timestamp, latest inspection outcome/time and closure time; a service note may invalidate the inspection. A note is not an obligatory stage. Closed tickets remain immutable. Asset service clearance is separate from ticket closure.
- Editors: action-specific guidance, accessible field error associations, character counts, failed clearance inspection guidance, destructive treatment of lost/retired actions. All controls retain native fallback. Existing permission checks and server transitions are authoritative.
- Confirmed operation feedback is set after the maintenance service returns; it records the action, not a claim about future issue eligibility. All displayed current status comes from fresh reads.
- HTTP 409: all maintenance mutation editors are suppressed in that response; original attempted fields and versions are retained in a read-only section with a reload action. Ordinary validation errors retain editable input where still permitted. Unknown outcomes use the exact original operation key and payload; no fresh service lookup is needed before showing retry.

## Preserved constraints
No change to Application, Domain or Infrastructure; no schema, dependency or seed changes. Original routes, antiforgery, scope, MFA, role checks, service hold rules, immutable history, concurrency and operation replay remain in place. No optimistic status updates. Existing scan interface and 50 latest actions history limit retained. No new cross-module approval or work-order system.

## Acceptance
Run `node scripts/ui/maintenance.test.cjs` and all earlier checks. Run full .NET tests using the pinned SDK when available; run browser acceptance for all role permissions, report, note, failed/pass inspection, note invalidation, close, separate clearance, custody blockers, exceptional states, conflict, unknown-outcome replay, long notes, keyboard navigation and 320–1440px screens. Actual SQL integration and physical scan remain outstanding. Source implementation is not release acceptance.

Next: U14 administration and organization management.
