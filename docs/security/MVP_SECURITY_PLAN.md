# NIAWMS MVP security implementation and verification

Status: proposed controls, not verified implementation. Read with [technical blueprint](../architecture/MVP_TECHNICAL_BLUEPRINT.md) and [release gates](../release/MVP_ACCEPTANCE_AND_LAUNCH.md).

## 1. Security boundary

**Execution:** verify controls with offline policy/route/input tests and real SQL-backed Identity, session, transaction and database-permission tests. Follow the [SQL integration guide](../operations/sql-integration.md) and recovery/hosting/UAT gates. Offline milestones never pass S/G/L acceptance gates.

Synthetic actor/repository overrides belong only to non-shipping tests or the separate loopback-only Day02 preview host, clearly labeled with synthetic/resetting data and isolated cookies/keys. No real personnel/credentials, HTTP-triggered production bypass or fallback on SQL failure. Preview behavior does not prove real authentication; Day02 evidence (archived: `docs/archive/revision6/evidence/day-02.md`) records its actual isolation checks.

Protect inventory integrity, employee custody information, credentials, approval authority, audit evidence and recovery material. Relevant threats include a curious employee changing a URL, a stolen operator session, forged browser requests, repeated/concurrent submissions, malicious text fields, privilege escalation and accidental database loss. The pilot handles internal organizational data; private-network hosting does not replace application authorization.

Trust boundaries: browser to web server; web identity to application command; application to database; runtime account to migration/admin account; production data to backups/import/export locations. Authenticate and authorize at those boundaries. QR labels and browser-supplied record IDs are untrusted input.

Use OWASP ASVS as a review reference, with relevant authentication, access-control, input, configuration and data-protection checks. This focused pilot checklist does **not** establish full ASVS compliance or a penetration-test certification. [OWASP ASVS](https://asvs.owasp.org/).

## 2. Permission matrix to implement on Day 1

Fixed named policies map to roles in code. No permission editor is required. Roles can combine, but explicit no-self-approval and scope rules always apply. Give every action a positive policy and deny unmatched actions by default.

Legend: **Own** = linked employee's records; **Dept** = actor's current department with matching request scope; **All** = pilot warehouse scope; **No** = denied. A System Administrator does not automatically gain warehouse or approval powers.

| Capability | System Admin | Warehouse Manager | Warehouse Operator | Department Manager | Employee | Auditor |
|---|---|---|---|---|---|---|
| Manage accounts / roles / departments / employees | Yes | No | No | No | No | No |
| Browse basic catalog / equipment availability | No* | All | All | All | All | All |
| Register/edit/deactivate catalog, assets, locations | No | All | All | No | No | No |
| See restricted cost/purchase details if recorded | No | All | No | No | No | All |
| Receive / issue / transfer consumable stock | No | All | All | No | No | No |
| Submit count / adjustment proposal | No | All | All | No | No | No |
| Review/post count / adjustment | No | All, different person | No | No | No | No |
| Create/view own equipment requests | No* | Own | Own | Own | Own | No* |
| Approve/reject equipment requests | No | No | No | Dept, different person | No | No |
| Cancel request before issue | No* | Own | Own | Own | Own | No* |
| Checkout / physically receive return | No | All | All | No | No | No |
| View assignments/request details | No | All | All | Dept + Own | Own | All |
| Report faults | No | All | All | Dept custody + Own | Own custody | No |
| Record return inspection | No | All | All | No | No | No |
| Clear maintenance / mark Lost or Retired | No | All | No | No | No | No |
| View stock balance / movements | No | All | All | No | No | All |
| View audit | Security/account subset | All | No | No | No | All |
| Delete/update audit or posted ledger | No | No | No | No | No | No |

`*` Grant a separate Employee role/active employee link if an admin or auditor also needs personal requester access. Warehouse roles can cancel their own pre-issue requests, under the same ownership rule as any requester. Department managers can approve only matching submitted requests, never their own; another assigned department manager must decide. The department on submission is frozen, and a requester department change requires cancellation/reapproval before issue.

All non-admin business roles require an active linked Employee. Operator recipient lookups expose only necessary employee code, name and department. Global catalog browsing exposes equipment identity/availability without revealing current custodians, private notes, purchase details or unrestricted history. Apply scope/field restrictions to details, QR targets, filters, totals and projections as well as lists.

Day06 offline implementation: custody rows/history follow Own, current manager department matched to DepartmentIdAtIssue, or authorized warehouse/auditor scope. Basic catalog may show Issued/service availability without an unscoped custodian name, custody ID or due date. Only warehouse roles with MFA can hand over equipment or record physical return. Submitted actor/custodian/due/state overrides are not bound. Return requires positive physical receipt, condition, inspection and bounded notes; damage/missing components cannot pass inspection. It preserves every existing hold, including Lost/Retired. Prepared runtime rights allow only ClosedAtUtc custody updates and append-only handover/return/service evidence. See Day06 evidence (archived: `docs/archive/revision6/evidence/day-06.md`); SQL permissions/concurrency and real identity/device acceptance remain unverified.

The application layer enforces policy and object scope even if a UI/controller check is bypassed. Queries must constrain rows before materializing or counting them. GUIs hiding buttons and unpredictable GUIDs are not access controls. [OWASP authorization guidance](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html).

Day07 offline controls: employee/department reports require matching current custody; warehouse roles report globally and record service work/inspection. Only Warehouse Manager with MFA closes/clears or marks Unavailable/Lost/Retired. Global read does not grant global reporting when Auditor combines with Employee/DepartmentManager. Historical fault scope is anchored to its original report custody or source return, with reporter ownership, rather than any past assignment to the asset. Ticket/asset versions, immutable service actions and atomic audit/result accompany each mutation. Notes invalidate a passed ticket inspection; closing requires a newer passed inspection, while clearing additionally checks all faults/custody and records a fresh passed inspection/Good-or-Fair condition. Denials log safe codes/correlation only. See Day07 evidence (archived: `docs/archive/revision6/evidence/day-07.md`); real SQL/identity acceptance is still deferred.

## 3. Required controls and pass criteria

These are project-specific defaults to implement and test. Adjust organizational policy values explicitly; do not silently remove controls to meet the date.

| ID / built by | Threat | Required implementation | Passing verification |
|---|---|---|---|
| S01 / D1 | Account takeover / default admin | Framework Identity hashing; minimum 14-character password, support long passphrases; no shared defaults; no public register endpoint; one-time protected bootstrap disabled after use | Registration is unavailable; weak password rejected; no cleartext credential storage; bootstrap cannot create another admin after completion |
| S02 / D1 | Brute force / recovery abuse | Login throttling by IP and account; initial policy 5 failed attempts triggers 15-minute account lockout, with measured IP limits; generic failures; secure admin-assisted reset with expiring one-time credential and forced change | Repeated bad logins throttle/lock; unknown user response does not reveal membership; reset token expires and cannot be replayed |
| S03 / D1 | Stolen or stale session | Secure, HttpOnly cookie; SameSite=Lax for same-origin app; 30-minute idle and 8-hour absolute lifetime; POST logout; TOTP MFA for Admin, Warehouse Manager/Operator and Department Manager; role/account validation every protected request for this small pilot | Cookie flags present over HTTPS; old session loses access on account disable/role removal; MFA required for privileged operations, including newly promoted users; sign-out and expiry tested |
| S04 / D1, each module | IDOR / privilege escalation | Fixed policies plus employee/department/object checks; no self-approval; active-account/employee checks; reject mass assignment of ActorId, Role, State, DepartmentId | Direct forged requests as another employee/department/role fail with no writes; denied record IDs do not leak detail |
| S05 / D1, each form | CSRF / accidental GET mutations | Global unsafe-method anti-forgery validation, including login/logout and JSON posts if introduced; state changes only via POST | Missing/invalid token fails; cross-origin forged form cannot approve/post; GET QR/detail links never change data |
| S06 / D2 onward | Stored XSS / injection | Razor output encoding; no raw HTML from notes; bounded allowlisted inputs/sorts; parameterized EF queries; no string-built SQL | Script payload in asset/fault notes renders as text; injection-like search cannot broaden query or execute SQL; invalid quantity/field lengths fail |
| S07 / D3–D7 | Fraud, races, replay | Atomic ledger/balance/audit, rowversion, SQL constraints, operation keys, immutable posted history; different-person adjustment review | All INT tests in acceptance document pass against SQL Server; unauthorized edits leave no side effects |
| S08 / D1, D9 | Credential/data exposure | Secret store or protected host configuration; no credentials in Git/logs/chat; .gitignore for local config, imports, backups, artifacts; scan tracked files and history; rotate if exposure occurs | No live secrets or real test fixtures committed; runtime logs redact credentials/tokens and sensitive personal content |
| S09 / D1, D9 | Privileged DB or key access | Separate migration and runtime DB identities; runtime has required DML only, no db_owner/DDL; no UPDATE/DELETE on audit/posted ledger; persisted protected data-protection keys; restrict filesystem and backup access | App identity cannot alter schema or mutate history; app still writes legitimate transactions; restart preserves key access; wrong identity cannot read keys/backups |
| S10 / D2, D9 | Transport / host spoofing / framing | HTTPS end-to-end as supported; valid DB TLS validation; HSTS after correct TLS; allowed hosts; trust forwarded headers only from selected proxy; CSP from local assets with frame-ancestors 'none'; nosniff; no permissive CORS | HTTP reaches HTTPS safely; certificate trusted on pilot device; spoofed Host/proxy headers cannot alter QR/login redirects; response headers inspected |
| S11 / D1 onward | Missing / altered accountability | Business success audit in same transaction; failed login, access denial and security failures in protected structured security logs; actor/time/entity/action/reason/correlation ID; redacted summaries | Audit failure aborts critical mutation; denials log without a successful business event; app UI/account cannot erase evidence |
| S12 / D8–D10 | Data loss / unsuitable retention | Minimal employee fields; approved retention table and data location; encrypted storage/backups using host capabilities; tested scheduled backup and separate restore; named key/recovery owner | Owner signs retention/location; backup accessible only to recovery staff; restored app reconciles; expired backups removable by approved process |
| S13 / D1, D9 | Vulnerable dependencies / unsafe deployment | Pin packages and local JS; scan direct/transitive dependencies and secrets; production error handler; no diagnostic endpoints exposed; reviewed migrations and artifact manifest | No unresolved high/critical finding; production errors reveal no stack/SQL; same validated artifact is used at release |
| S14 / D8–D9 | Resource exhaustion / information leaks | Bounded pagination/input sizes; login and expensive-query rate limits; operation timeouts; minimal public health response; detailed readiness restricted | Excess requests rejected gracefully; no unbounded list; health response contains no connection string, stack trace or inventory data |

ASP.NET Core Identity settings are configurable rather than automatically matching this project's values. Implement explicit cookie/password/lockout configuration and verify the behavior. [Identity configuration](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0).

Anti-forgery protection is required with browser cookie authentication. Add it consistently to the selected MVC/Razor implementation; do not rely on SameSite as the sole control. [ASP.NET Core anti-forgery guidance](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).

Persist application data-protection keys outside replaceable publish directories and protect their access and encryption material. Test restart and restore with the selected host identity. [ASP.NET Core data-protection configuration](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0).

## 4. Identity operations that must be finished, not stubbed

Bootstrap creates the first administrator only through an operator-controlled local/deployment mechanism using a short-lived secret. Enrollment forces password change and MFA setup before admin operations. Supply secrets through secure configuration; never commit a bootstrap password or leave a public bootstrap URL.

User creation and reset use framework tokens and a verified out-of-band handoff by the administrator; automatic email is not required for this pilot. The reset/initial credential is single use, expires (proposed 30 minutes) and is never logged. Lost-MFA recovery requires identity verification by the designated administrator and an audited reset; recovery codes are shown once to the user and must be stored securely by them. Maintain a controlled recovery procedure for the sole admin account so enforcing MFA does not create permanent lockout.

Account disabling, password reset, role changes and department changes increment an authorization/session version or update an equivalent server-side stamp. Validate the current account/version on every protected request; relying only on role claims in a long-lived cookie is insufficient. Test every revocation path. Protect against disabling/removing the last active administrator without an approved replacement.

## 5. Audit, privacy and operational responsibility

Audit events record identifiers and necessary state changes, not entire arbitrary entity dumps. Never record passwords, cookies, tokens, MFA secrets or unnecessary employee data. Use security logs for denied attempts because the rejected business transaction cannot commit its success audit. In incident review correlate the two using CorrelationId.

Append-only application permissions do not make data tamper-proof against a database administrator. Restrict DBA access, keep independent backups, and record privileged operational changes. Do not advertise an immutable forensic ledger beyond the controls actually implemented.

Before launch, the organizational owner must record retention periods for operational movements/custody, audit/security logs, import files and backups. Proposed initial operational defaults: retain movements/custody throughout the pilot with no deletion UI; retain diagnostic/security logs 90 days; retain 14 daily protected backups; delete temporary verified import copies after reconciliation when organizational policy allows. These are proposals, not legal or organizational requirements. No real pilot begins until the owner confirms suitable periods and access.

## Day08 implemented boundaries and pending acceptance

The Day08 evidence (archived: `docs/archive/revision6/evidence/day-08.md`) records scoped report counts/pages and restricted audit; immutable durable import source keys with atomic business/audit/receipt/provenance; a private Identity password/lockout/authenticator console session; per-row access revalidation; and maintenance/read-only gates. CSV modes are assets and opening stock only. Dry-run writes no import/business records, while authentication may update Identity security bookkeeping. Real source CSVs remain outside Git/web root, and no HTTP upload/import route exists. See [the loader contract](../data/README.md).

Report scope preserves department at issue and submitted-request history; submitted actor/role/department never grants access. Failed reports are unavailable, not zero. Admin-alone sees security/account/organization audit, WarehouseManager/Auditor operational audit. Global custody reading does not grant request reading or mutation authority. MFA setup GET now only renders consent; a CSRF POST starts enrollment.

Offline tests and preview are construction evidence only. Actual SQL transactions/constraints/rowversion/runtime grants, real Identity/MFA/revocation, distributed operational state, physical device/accessibility and approved retention/recovery/support remain mandatory Day09/10 checks. The pilot uses one drained web instance during maintenance imports; setting a console flag alone is not sufficient coordination.

## 6. Findings and release rule

Track each finding with ID, reproduction, affected operation/data, severity, fix, evidence and owner. Treat broken authorization, secret exposure, stock corruption, duplicate custody and inability to recover as launch-blocking even if a scanner assigns a lower label. Automated scanning does not replace manual permission and workflow tests.

No unresolved Critical/High security finding at launch. Moderate/Low findings need documented disposition and a named owner/date; a scope or integrity gate cannot be waived merely by relabeling its severity. See the full [go/no-go checklist](../release/MVP_ACCEPTANCE_AND_LAUNCH.md).
