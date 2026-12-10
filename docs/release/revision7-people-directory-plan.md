# Personnel lookup contract — Checkpoint 06

Status: current Checkpoint 07 Release build, application/DI and isolated SQL suites pass; see [current evidence](checkpoint07-local-integration.md). Checkpoint 07 moved the RequestPerson DTO into `NIAWMS.Application.Organization` without changing its fields. References below to retaining its prior namespace describe the Checkpoint 06 decision, not current ownership. The owner waived unavailable Checkpoint 05/06 baseline builds on 10 December 2026; historical compiled equivalence is not claimed. See [current acceptance](revision7-acceptance.md).

## Verified current dependencies

| Consumer | Actual request-store calls | Decision |
|---|---|---|
| MaintenanceService | PersonAsync | Narrow to personnel lookup |
| ReportingQueries | PersonAsync | Narrow to personnel lookup; preserve request and custody permission checks |
| PilotImporter | PersonAsync | Narrow to personnel lookup; preserve error and employee validation |
| RequestService | PersonAsync and request persistence operations | Retain workflow store; consider explicit lookup separately |
| CustodyService | PersonAsync, FindAsync, DetailsAsync, ExpectVersion | Retain legitimate request workflow coupling; do not replace store wholesale |

The existing SQL lookup requires an active employee, active department, active user account and no pending mandatory password change. The synthetic adapter checks employee and department activity only; it has no real account store. Both existing implementations are unchanged. `RequestPerson` also serves `ICustodyStore.RequesterAsync`; retain its existing type identity in the first change. Do not rename or change its fields at the same time as interface segregation.

## Implemented candidate and remaining acceptance

1. Introduce `IPeopleDirectory` under Application Organization, returning the existing `RequestPerson?` and exposing only `Task<RequestPerson?> PersonAsync(Guid userId)`.
2. Have `IRequestStore` inherit that interface temporarily, removing only the duplicate declaration. This preserves the ability of current request-store implementations and synthetic test support to satisfy lookup callers.
3. Change the three lookup-only service constructor parameters to `IPeopleDirectory`; preserve method bodies. Keep RequestService and CustodyService unchanged in this change.
4. Register the interface in production DI as a scoped alias to the registered `IRequestStore`, and in PreviewHost as a singleton alias to its synthetic workspace. Do not instantiate a separate store or widen authorization scope. Inspect all test composition roots and direct construction sites.
5. Added focused tests for active and inactive employees/departments, missing user, actor/employee mismatch, directory-only construction, DI scope identity, disabled accounts and mandatory password change. Existing MFA/scoped report and workflow tests are retained; current compiled and isolated SQL suites pass as recorded in the linked local evidence. Unavailable historical baseline comparison is waived, not verified.
6. Only after a passing behavioral checkpoint consider extracting a separate SQL people-directory implementation, and consider renaming `RequestPerson` or moving shared type namespaces as independent compatibility changes.

## Acceptance

No permission, actor scope, error code, transaction, query predicate, database migration or production preview boundary changes. Verify locked restore/build, full offline tests and relevant SQL integration. Record approved contract changes, replace temporary reconstruction constraints with explicit behavioral and architecture checks, and retain the immutable checkpoint 02 evidence.
