# NIAWMS MVP acceptance tests and launch checklist

Binding MVP acceptance requirements. See [current candidate acceptance](revision7-acceptance.md), [blueprint](../architecture/MVP_TECHNICAL_BLUEPRINT.md) and [security plan](../security/MVP_SECURITY_PLAN.md). Prior results remain in the historical archive and do not establish current acceptance.

## 1. Evidence rules and module gates

**Execution order:** complete locked build/offline tests, then G01–G08 and INT01–14 in an isolated SQL environment; complete recovery/G09 and UAT/release/G10. Missing prerequisites are BLOCKED, never PASS. Preparing tests does not mean they ran.

Use PASS, FAIL or BLOCKED with a date, commit/artifact identity, environment, command/scenario and report path. A test that could not run is BLOCKED, not PASS. Keep synthetic test data in fixtures; keep secrets and real employee information out of reports committed to Git. Prefer automated tests for integrity/authorization rules and human UAT for real workflow/device behavior.

| Gate | Required evidence | Status |
|---|---|---|
| G01 | Fresh build/migration; identity role tests; account revoke/reset/MFA demo; initial deployment artifact | NOT ACCEPTED — current candidate evidence required |
| G02 | Catalog/asset constraints; search/deactivation/history tests; authorized/unauthorized physical QR scan; staging URL | NOT ACCEPTED — current candidate evidence required |
| G03 | Receipt/issue UI + SQL ledger reconciliation; INT01–INT04 | NOT ACCEPTED — current candidate evidence required |
| G04 | Transfer/count/adjustment UI + reviewer permissions; INT05–INT07 | NOT ACCEPTED — current candidate evidence required |
| G05 | Own/department request views; state/approval/ownership and concurrent decision tests | NOT ACCEPTED — current candidate evidence required |
| G06 | Scan/check-out/return demo; INT08–INT11; custody scopes | NOT ACCEPTED — current candidate evidence required |
| G07 | Fault/inspection/clearance demo; INT12; lost/retired return tests | NOT ACCEPTED — current candidate evidence required |
| G08 | Scoped reports reconcile; pilot import dry run/replay/error tests; verified data totals | NOT ACCEPTED — current candidate evidence required |
| G09 | Full test/security results; deployment rehearsal; restore/rollback evidence; performance/mobile checks | NOT ACCEPTED — current candidate evidence required |
| G10 | Named UAT participants/results; completed L01–L12; launch record or explicit no-go | NOT ACCEPTED — current candidate evidence required |

## 2. Fixed acceptance fixtures

Synthetic organization: Production and IT departments; Main warehouse; bins A and B. Accounts: one system administrator, warehouse operator, a separate warehouse manager, a Production manager, an IT manager, one employee in each department and an auditor. Add a second Production manager to test approval of the first manager's own request.

Catalog: serialized camera, serialized laptop and quantity-managed HDMI cable with whole-unit quantity. Assets: `CAM-001` and `IT-001`. Begin stock at zero and add opening stock through receipts. Use a controllable test clock; production time always comes from the server. Test quantity precision and UTC/local conversions around the due-date boundary.

Database tests run on isolated SQL Server databases using the same provider and migration path as production. Do not use EF InMemory or SQLite to prove SQL Server rowversion, filtered indexes, locking or transaction behavior. Each concurrency actor needs its own DbContext/connection. Use synchronization barriers so operations contend on the same starting state; simply launching sequential calls proves nothing about races.

The test runner must allowlist the test database/server and refuse cleanup against production or unknown databases. Never run destructive reset/drop fixtures with production credentials.

## 3. Core integrity tests

| ID | Setup and action | Exact required result |
|---|---|---|
| INT01 Receipt / issue | Receive 100 cables at A; issue 5 to the Production employee | A=95; two movement headers, signed lines +100/−5; correct actor/recipient; two successful audit events |
| INT02 Replay / mismatch | Submit one receipt key twice, including simultaneous duplicate requests; reuse key with a changed quantity | One receipt/balance effect and same successful result reference for matching retries; changed payload rejected; no second success audit |
| INT03 Competing issues | A=10; two separate actors concurrently issue 7 with different operation keys | Exactly one success, one business/concurrency conflict; A=3; only one −7 movement; no negative stock |
| INT04 Failure rollback | Inject a test-only failure after balance mutation or before audit/receipt completion | No committed balance delta, movement, success audit or completed receipt; same key can retry after rollback; no failure injection endpoint in production |
| INT05 Transfer atomicity | A=100, B=0; transfer 30 A→B; repeat with failure between updates and with two competing transfers | Successful case A=70/B=30 with two equal/opposite lines; failed case leaves both original balances; contention cannot overspend; aggregate stock conserved |
| INT06 Count review | After transfer issue 5 from B; count B=23 against snapshot 25; submit/review as different manager | Approved adjustment −2 linked to count; A=70/B=23/total=93; repeat post has no effect; same-person review rejected; reason retained |
| INT07 Stale count / correction | Open count then post any movement before reviewing; test zero variance and a negative-stock adjustment | Stale snapshot rejected and recount required; zero variance is audited with no zero ledger line; correction cannot make stock negative; old movement cannot be edited/deleted |
| INT08 Competing checkout | Two approved requests target CAM-001; two operators check it out simultaneously | Exactly one Checkout, one open AssetCustody and one Issued request; other request remains Approved; conflict displayed; unique index prevents a second active custodian |
| INT09 Return replay / inspection | Return an issued asset twice with same key and with different keys; include condition and receiving bin | One ReturnRecord; one custody closure; no duplicate fault/inspection; request closed with history; missing required inspection/condition rejected |
| INT10 Damaged return | Return CAM-001 with damage/missing-component notes | Custody closes, fault is created, service held, history consistent; subsequent checkout denied until authorized inspection clearance |
| INT11 Cancel / issue race | Concurrently cancel and check out the same Approved request | One transition wins; if cancelled, no checkout/custody; if issued, cancellation fails; no mixed state |
| INT12 Fault / checkout / clearance race | Concurrently report a fault and check out an eligible asset; also attempt clearance during active custody/open fault | If fault wins, issue fails; if issue wins, fault can be retried and preserves open custody; no second custody; clearance while custody/fault remains is denied |

| INT13 Scoped report consistency | Query every role, private drafts, moved employees, overdue boundaries, balances/ledger and missing balance pairs on real SQL | Scoped counts/lists agree; department at issue preserved; unavailable is not zero; consistency check is read-only |
| INT14 Pilot import provenance | Dry-run, actual Identity/MFA, interrupt/failure after SQL save, global source-key race/replay across operators/batches and changed row hash | No partial business/provenance/audit/receipt commits; no duplicate opening stock/assets; rowversion/runtime grants and session revocation hold |

Also automate these invariants: duplicate normalized tag/item code; invalid tracking-type use; inactive records; quantity overflow/precision; request self-/cross-department approval; simultaneous approve/cancel; tampered due/actor/requester; immutable approved details; ordinary return of Lost/Retired equipment; request issue before start/after due; requester disabled/transferred department; tracking-type edits after references; return to inactive bin.

All required INT tests must pass. Run deterministic race cases repeatedly (proposed ten iterations each) during Day 9 and preserve result counts. Repetition complements, but does not replace, enforced constraints and controlled contention.

## 4. Authorization and security tests

For every protected write, test anonymous, permitted actor, wrong role, wrong record scope and stale/disabled session. Check both response and database side effects. For sensitive reads, test guessed IDs and aggregate totals as well as list pages. Maintain the matrix from [security plan](../security/MVP_SECURITY_PLAN.md), S01–S14, as executable cases or documented manual checks.

Mandatory negative scenarios:

- Employee A cannot open Employee B's request, custody or private asset history by changing a URL/form field.
- Production manager cannot read or approve IT requests; a manager cannot approve their own request even when they hold several roles.
- Warehouse operator cannot review their own count or invoke manager-only clearance; auditor cannot perform any mutation.
- System Admin alone cannot issue stock or approve equipment; assigning a business role is audited and triggers privileged MFA enforcement.
- A disabled account and an account with removed roles lose access through an already open browser session.
- CSRF-free/invalid-token request cannot receive, transfer, approve, check out, return, change roles or log out.
- Script/SQL-like content is safely treated as text; oversized inputs and unbounded queries are rejected.
- Runtime database identity cannot modify schema or change/delete posted ledger/audit records.
- Error and health pages do not reveal SQL, secrets or private records; QR and login return URLs cannot be redirected to an attacker-controlled host.
- Login lockout, password reset expiry/replay, forced password change and MFA recovery procedure are exercised.

Run dependency and secret scans plus targeted manual review. Do not equate a clean scanner result with secure authorization. Record reproduction and fix evidence for findings, with no unresolved High/Critical at release.

## 5. Reports, data, usability and workload checks

| Area | Acceptance check |
|---|---|
| Reconciliation | For every tested item/location, stored balance equals sum of ledger lines; no negative balances; transfers net to zero |
| Asset integrity | No asset has multiple active custodians; every active custody points to a valid checkout/employee; derived availability obeys service/fault/custody state |
| Request integrity | Issued request has exactly one checkout; cancelled request has none; returned/closed request has the correct inspected return |
| Reports | Asset register matches source assets; assignments match open custody; stock report matches ledger; movements/history contain authorized records only |
| Overdue | A custody with due time earlier than now and no close time is overdue; equal-to-now boundary and timezone conversion tested; returned item immediately disappears |
| Import | Dry run makes no writes; invalid references/duplicate keys detected; corrected data applies; interrupted batch resumes; rerun creates no duplicates; altered previously imported row flagged |
| Mobile / QR | Actual pilot phone reaches HTTPS URL, logs in and returns to asset; scan at issue and return; denied camera permission is irrelevant with native scanner/manual tag fallback; no data changes on scan |
| Accessibility | Keyboard-operable forms, labels, visible focus, readable errors, status not conveyed by color alone; no claim of full WCAG certification |
| Performance | Proposed staging test: 5,000 assets, 100,000 movement lines, 20 concurrent read users for 5 minutes; p95 common list/search <=2s; zero unexpected server errors; record hardware and dataset |
| Browser resilience | Double-click, back/refresh, retry after lost response, expired session mid-form and concurrency conflict give clear outcomes without duplicate operations |

Performance targets are proposed pilot criteria, not measured results. Confirm the representative workload on Day 1. If it is changed, record why and retain authorization/integrity requirements. The 50-asset initial dataset alone is not adequate evidence of larger-scale capacity.

## 6. UAT script for Day 10

Run in staging first using named participants and the fixed fixture, then perform approved minimal smoke checks after deployment. Record expected/actual result and participant acceptance for each step.

1. Administrator creates/activates the pilot users, assigns roles and demonstrates disabling a logged-in test user.
2. Operator registers CAM-001 and IT-001 in the correct catalog/categories/bins and prints labels. Scan both on the pilot device.
3. Employee submits a camera request with purpose and dates. The other department manager and employee cannot approve it; the correct manager can.
4. Operator scans and issues the approved camera. Show custodian, condition and due date. A second issue fails.
5. Return the camera with damage notes. Custody ends; maintenance hold appears. Attempted checkout fails.
6. Warehouse manager records inspection/repair notes and clearance. The asset becomes eligible only after all blocking conditions are gone.
7. Receive 100 cables at A, transfer 30 to B, issue 5 from B, count 23 at B, and have the different manager review/post the discrepancy. Verify A=70, B=23 and total=93.
8. Inspect audit/history for the actors, reasons and timestamps. Attempt an unauthorized report URL. Verify it does not disclose other employees' information.
9. Use a separate overdue fixture to check own/department/global assignment scopes and due-time behavior.
10. Show the Day 9 restore/rollback evidence, user guide and support contact. Participants record any defects and accept or reject their workflow.

Do not use fake receipts/returns against real production stock merely for a demo. Production smoke checks use designated test items or approved real pilot transactions with reconciliation.

## 7. Deployment and operations preparation

By Day 9 produce the following artifacts (these paths are intended outputs of implementation):

| Artifact | Contents |
|---|---|
| `docs/operations/deployment.md` | Target environment, runtime/DB versions, safe commands, roles, TLS/network setup, config names, migration and release procedure |
| `docs/operations/recovery.md` | Actual selected backup/restore mechanism, key access, recovery times, rollback, drills and responsible people |
| `docs/operations/user-guide.md` | Request/approve/issue/return/count/maintenance instructions with troubleshooting |
| `docs/operations/support.md` | Owner, support contact, incident severity, escalation, log/health locations and recovery responsibilities |
| `docs/data/import-report.md` | Source approval, counts, rejected rows, hashes/source keys and reconciliation totals; no unnecessary personal data |
| `docs/evidence/release-manifest.md` | Commit, artifact hash, SDK/runtime/packages, migration ID/hash, config version identifiers, test reports and findings |
| `docs/evidence/uat.md` | Participants, scenario outcomes, open defects, acceptance and date |

Use staging and production databases/accounts with separate credentials. Validate production read-only/maintenance mode rejects all mutations, including any import tools. Make liveness minimal; keep DB readiness/detail access internal. Monitor unexpected errors, repeated authentication failures, failed backups and reconciliation anomalies. Verify that an alert reaches a named support person through an approved operational channel; a logging configuration alone is insufficient.

### Backup and restore drill

Proposed starting objectives: recovery point objective (RPO) <=24 hours of data and recovery time objective (RTO) <=4 hours. These must be approved against actual operational needs; tighter targets require a more frequent/tested backup or point-in-time strategy before launch.

1. Configure automated daily backups (or selected service's supported equivalent), protected storage separate from the application host, retention and backup-failure/staleness alerts. Verify a scheduled run actually completes.
2. Record a test checkpoint: migration version, asset/custody counts, item/location balances and ledger totals. Record backup completion time and recovery material needed.
3. Restore to a **new, isolated database**, using the actual target platform procedure. Do not overwrite production. For encrypted backups/databases, prove that the required certificates/keys are available to the recovery operator.
4. Start an isolated application with restored database and appropriate data-protection keys/config. Verify login/MFA/account state, custody, audit, ledger reconciliation and a test workflow. Prevent the recovery instance from being mistaken for the live app.
5. Record elapsed recovery time, backup checkpoint age, commands/provider operation IDs, discrepancies and operator. Compare measured result with RPO/RTO. A successful backup verification command without a restore does not satisfy this gate.

For self-managed SQL Server, follow the supported restore procedure and include encryption certificates where applicable. [Microsoft SQL Server restore guidance](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/restore-a-database-backup-using-ssms?view=sql-server-ver17). For managed SQL, replace the procedure with the provider's tested recovery mechanism rather than assuming `.bak` access.

### Deployment and rollback rehearsal

1. Identify the exact prior and new artifacts and migration states. Prefer additive schema changes compatible with the prior artifact throughout this pilot. Inspect generated SQL; no startup migrations.
2. Put the target in maintenance mode and drain in-flight writes. Take a verified pre-change recovery point; securely preserve configuration and keys. Use a separate migration identity.
3. Apply the reviewed migration and deploy the new published artifact. Check runtime startup, health, auth, reports and reconciliation before re-enabling writes.
4. Rehearse an app-only rollback to the prior artifact against the migrated schema. If incompatible, do not improvise a destructive down migration; use a tested forward fix or the recovery procedure.
5. If a database restore is necessary after real writes occurred, stop writes, preserve the current failed database, identify transactions after the restore point and reconcile/re-enter them through approved commands. Document possible data loss and obtain the operational owner's recovery decision before switching. Never silently restore away accepted transactions.

Rollback triggers: unauthorized access, incorrect stock/custody, failed critical smoke check, unrecoverable startup/migration error, or sustained server failures. Keep maintenance mode enabled while deciding. Cosmetic issues alone need not trigger rollback if mandatory checks remain valid.

## 8. Launch go/no-go checklist

All boxes are intentionally unchecked. Link evidence and name the responsible person before marking them.

- [ ] **L01 Scope and workflow:** warehouse, IT/production representatives and owner accept the pilot boundary, roles and single-asset workflow.
- [ ] **L02 Build and functionality:** G01–G08 pass on the release candidate; no missing required workflow or unresolved blocking defect.
- [ ] **L03 Data integrity:** INT01–INT14 pass against actual SQL Server; race/replay/failure evidence retained; all ledger/custody reconciliation checks pass.
- [ ] **L04 Security:** S01–S14 pass where applicable, with a reason for any true non-applicability; no unresolved High/Critical or authorization/integrity defect.
- [ ] **L05 Target readiness:** actual hosting, data location, licensing/service plan, TLS, database isolation, secrets, keys and production identities accepted and tested.
- [ ] **L06 Pilot data:** verified source records successfully loaded/reconciled in the staging rehearsal; production import inputs frozen; rejected/ambiguous data resolved; no synthetic data confused with live inventory.
- [ ] **L07 Recovery:** scheduled backup works, isolated restore measured within accepted RPO/RTO, required keys available, rollback demonstrated.
- [ ] **L08 Operations:** tested logs, health checks and alerts; named owner/support contact; retention and incident/recovery procedure recorded.
- [ ] **L09 User acceptance:** named pilot users complete the UAT script, including physical QR scan, and receive operating guidance.
- [ ] **L10 Candidate identity:** immutable published artifact, reviewed migration and release manifest match the tested candidate; all post-test fixes revalidated.
- [ ] **L11 Go-live decision:** owner records approval of the exact candidate, destination, data, users and timing; remaining nonblocking issues have owner/date.
- [ ] **L12 Launch smoke and handover:** production pilot import reconciles with the accepted source; authenticated access/scopes and approved first transactions succeed; balances/custody reconcile; monitoring and support handover complete.

Before deployment, L01–L11 must be satisfied. L12 is evaluated immediately after deployment before declaring the pilot live. Failure triggers maintenance mode and the documented recovery/rollback response.

## 9. Requirement coverage against the original proposal

This maps every FR/NFR to implementation or explicit deferral. A mapping is not evidence that the requirement is done.

| Original IDs | Delivery / scope decision | Evidence |
|---|---|---|
| FR-01–05 | Day 1 identity, organization and account/permission audit | G01; S01–04, S11 |
| FR-06 | SSO deferred, as in proposal | Scope record |
| FR-07–13 | Day 2 catalog, tracking types, unique assets, QR and retained history | G02; database constraints and scan demo |
| FR-14 | Photos/documents deferred | No upload surface in pilot |
| FR-15 | Day 2 pilot warehouse/locations | G02 |
| FR-16–17 | Day 3 receipts and recipient-linked consumable issues | G03; INT01–04 |
| FR-18–20 | Day 4 atomic transfers, reasoned adjustments and reviewed counts | G04; INT05–07 |
| FR-21–22 | Days 3–4 nonnegative stock and full movement trail | INT01–07; S07/S11 |
| FR-23 | Days 3/8 on-hand and available views; equal quantities because no reservations | G03/G08; reconciliation |
| FR-24 | Configurable low-stock alerts deferred; not a launch dependency | Scope record |
| FR-25–26 | Day 5 request and single-stage department approval | G05; ownership/state tests |
| FR-27–31 | Day 6 eligibility, scanned issue, unique custody and inspected return | G06; INT08–11 |
| FR-32 | Days 6–7 damaged/unavailable asset block | G06/G07; INT10/12 |
| FR-33 | Days 5–6 own/department requests and custody status | G05/G06; scope tests |
| FR-34 | Day 8 query-derived overdue view | G08; clock boundary tests |
| FR-35–38 | Day 7 fault records, hold, inspection and authorized clearance | G07; INT12 |
| FR-39 | Advanced service/vendor maintenance deferred | Scope record |
| FR-40–44 | Day 8 dashboard, register, assignment, stock, history and scoped reports | G08; report reconciliation and IDOR tests |
| FR-45 | Audit written from Day 1 in each module; viewer Day 8 | S11; rollback/audit tests |
| FR-46–47 | CSV/Excel export, PDF and advanced analytics deferred | Scope record |
| NFR-01 | Security throughout, consolidated Day 9 | S01–S14; L04 |
| NFR-02 | Days 3–7 transactions/concurrency | INT01–INT14 |
| NFR-03 | Actor, UTC time, action/entity/reason audit | S11; G08 |
| NFR-04 | Automated backup and demonstrated restore | G09; L07 |
| NFR-05 | Four-layer boundaries, reviewed migrations, tests and source checkpoints | G01–G09; release manifest |
| NFR-06 | Minimal employee data, scope restrictions, owner-approved retention | S04/S08/S12; L08 |
| NFR-07 | Agreed staging workload and measured p95 | Performance report; G09 |
| NFR-08 | Hosting/service owner and RPO/RTO agreed; no unmeasured uptime claim | L05/L07/L08 |
| NFR-09 | Responsive lists/forms and actual device workflow | G02/G06/G09; UAT |
| NFR-10 | Basic keyboard/labels/focus/error checks; full accessibility audit deferred | G09; documented limitations |

## 10. Pilot follow-through

During the first week after launch, the owner checks failed operations, stock/custody reconciliation, overdue exceptions and backup status each working day. Codex can help investigate recorded defects and prepare tested fixes; it is not an assumed always-on operator. Freeze expansion until the first review confirms accurate data and usable workflows.

Exit the small pilot only after the owner reviews usage, unresolved findings, recovery results and requested workflow changes. Expand users/assets gradually; keep advanced features in the post-MVP backlog.
