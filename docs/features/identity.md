# Identity and organization

Current presentation refinement (10 December 2026): the managed-account editor groups username/password on wider screens, keeps employee/role groups full width, and places confirm/cancel together. Phone fields/actions remain single-column and full-width; generated lookup helpers do not submit extra fields. Original account authorization, private password handling and role boundaries remain unchanged. See [current form/table contract](../design-system/forms.md) and [audit evidence](../release/checkpoint07-form-table-audit.md).

Subsequent owner-requested visual refinement removes the enclosing sign-in card outline, uses rounded filled fields, and places the existing Show/Hide action inside its password field. Reset/password/MFA pages share this treatment; operational forms inherit the softer field style and simpler section dividers. Account role choices keep their checked/focus cues with fewer nested outlines. No Razor/controller/authentication or credential-handling change was needed. See [softer forms evidence](../release/checkpoint07-soft-forms.md).

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: foundation implemented; G01 SQL verification deferred to Day09.** See execution evidence (archived: `docs/archive/revision6/evidence/missing-day-01.md`) and [setup instructions](../operations/development.md). Requirements: FR-01–05, FR-45 foundation; NFR-01, NFR-03, NFR-05–06. Security: S01–04, S08–09, S11, S13. Outcome target: a real SQL-backed application with managed users and enforceable roles.

## Entry conditions and boundaries

Inspect the actual repository and tools. At planning time there is no application or Git repository, and .NET/SQL development access is unconfirmed. Create missing prerequisites; do not replace an existing implementation if another session has progressed. Use synthetic departments/employees and separate test accounts.

Build accounts, employees, departments, sign-in, MFA, administrative lifecycle and an authenticated navigation shell. Do not build asset/stock screens today. Obtain workflow/hosting input while continuing local work. SSO and public registration are excluded.

## Design decisions

| ID | Decision and rationale | Alternative / consequence |
|---|---|---|
| D01-01 | Four projects: Domain, Application, Infrastructure, Web; one deployment | Separate services would add authentication and distributed transaction work without pilot benefit |
| D01-02 | Identity cookies with framework hashing/tokens; GUID user IDs | No custom password/JWT system; import tools later need an explicit authenticated operator mechanism |
| D01-03 | Roles map to fixed permission policies; record scope is checked separately | Role alone cannot approve another department's request; no permission-builder UI |
| D01-04 | Load current account authorization state on every protected request | Small pilot accepts a DB lookup for immediate next-request disable/role-revocation behavior |
| D01-05 | Domain is framework-independent; one scoped EF context shared with Identity persistence | Account/role mutation and its success audit must participate in the same transaction |
| D01-06 | Dependency-free responsive CSS for the foundation shell | Keeps assets local with a restrictive CSP and no frontend build/CDN dependency; reconsider Bootstrap only if later UI complexity justifies it |
| D01-07 | U03, 15 November: separate bounded auth layout; clear submitted passwords/tokens/codes on failed renders, and reveal issued secrets deliberately | Existing password, MFA, lockout, recovery and session policies remain authoritative; no new identity provider or recovery channel |
| D01-08 | U03: derive employee account links from current server records on organization edits; new employees have no link until account creation | Remove the submitted UserId field from the employee form contract; Infrastructure still enforces link immutability |
| D01-09 | U03: render read-only account/admin samples only in the separate Development preview; no admin adapter or admin cookie | Forms disabled, actual Account/Admin routes blocked, secret-disclosure samples unavailable; SQL acceptance still required |

These are technical defaults. Actual role holders, hosting and workflow acceptance remain organizational decisions O01–O03.

## System and security diagrams

```mermaid
flowchart TB
    Browser[Untrusted browser] --> TLS[HTTPS boundary]
    TLS --> Cookie[Cookie and fresh account validation]
    Cookie --> Policy[Endpoint permission and CSRF check]
    Policy --> App[Application use case and record scope]
    App --> Domain[Domain rules]
    App --> Unit[Shared unit of work]
    Unit --> DB[(Identity and business SQL database)]
    Unit --> Audit[Audit rows in same transaction]
    Admin[Deployment identity] -. schema changes only .-> DB
```

```mermaid
sequenceDiagram
    actor User
    participant Web
    participant Identity
    participant SQL
    User->>Web: Login with anti-forgery token
    Web->>Identity: Validate credentials and lockout
    Identity->>SQL: Read account and credential state
    Identity-->>Web: MFA or password-change challenge
    User->>Web: Complete required challenge
    Web-->>User: Secure authenticated cookie
    User->>Web: Protected action
    Web->>SQL: Validate active account and authorization version
    Web->>Web: Permission plus resource scope
    Web-->>User: Authorized result or safe rejection
```

## Data and application contracts

Use `ApplicationUser : IdentityUser<Guid>` with IsActive, MustChangePassword and AuthorizationVersion. Employee has unique EmployeeCode, optional unique UserId, DisplayName, DepartmentId and IsActive. Department has unique normalized code and IsActive. Create AuditEvent with actor, UTC time, action, entity, outcome, correlation ID and redacted changes.

Use Identity-managed token/MFA persistence; do not implement cryptography. Add immutable audit INSERT/SELECT rights to the runtime principal; schema rights belong to the migration principal. Identity managers may save internally: ensure they share the transaction before calling them for an audited account change.

**C# contract sketch — implement in Application/Abstractions:**

```csharp
public sealed record ActorContext(
    Guid UserId,
    Guid? EmployeeId,
    Guid? DepartmentId,
    IReadOnlySet<string> Permissions,
    bool MfaSatisfied);

public interface ICurrentActor
{
    Task<ActorContext> RequireAsync(CancellationToken cancellationToken);
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
```

`RequireAsync` uses authenticated server state, rejects disabled accounts and resolves current organizational links. Privileged application commands also require MFA; a forged form field or newly granted role must not bypass enrollment. Avoid storing a stale role/department snapshot as the sole authority.

**MVC registration fragment — integrate after actual Identity registration:**

```csharp
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
    options.AddPolicy("Accounts.Manage", policy =>
        policy.RequireRole("SystemAdministrator"));
});
```

This fragment is not the complete security configuration. Explicitly implement session-version checking, MFA enforcement, resource authorization, cookie lifetimes, safe AllowAnonymous login/challenge routes and password/reset rules. Keep exception/error handling from redirecting endlessly when the database is unavailable.

## Security implementation

Implement the [shared six-role matrix](../security/MVP_SECURITY_PLAN.md). Admin role has account authority, not inventory/approval authority. Business roles require an active Employee. Add login throttling/lockout, minimum 14-character passphrases, secure HttpOnly SameSite cookies, 30-minute idle and 8-hour absolute session limits, POST logout and framework anti-forgery.

Bootstrap the first administrator through a one-time operator-controlled mechanism; require password change and MFA before admin work. Create/disable/reset/role-change actions are audited and invalidate affected sessions. Protect the last active administrator from removal. Reset credentials expire, are single use and are handed off through a verified channel; no email integration is necessary. Implement audited MFA recovery and protected emergency administrator recovery.

Validate role changes by changing AuthorizationVersion/security stamp and rejecting old cookies on the next protected request. Protect SQL credentials, encryption/key storage and logs. No shared seeded production password or public registration route. A successful audit insertion is a transaction requirement; denied attempts go to redacted security logs.

## File and migration targets

| Path to create | Responsibility |
|---|---|
| `src/NIAWMS.Domain/Common/` | Domain errors and base value types |
| `src/NIAWMS.Application/Identity/` | Account/organization commands and permission checks |
| `src/NIAWMS.Application/Abstractions/` | Actor, clock, audit and unit-of-work contracts |
| `src/NIAWMS.Infrastructure/Identity/` | Framework Identity adapters and session validation |
| `src/NIAWMS.Infrastructure/Persistence/` | Shared context and `InitialIdentityOrganization` migration |
| `src/NIAWMS.Web/Controllers/` and `Views/` | Login/MFA, admin accounts, employees/departments, shell |
| `tests/NIAWMS.Web.Tests/` | Real protected-route authentication/authorization tests |
| `scripts/build/validate.ps1`, `global.json` | Fail-fast checks and pinned verified SDK |

## Ordered implementation tasks

1. Check `dotnet --info`, Git and isolated SQL access. Initialize source control/exclusions if missing. Pin SDK/package versions; create `.sln`, four production projects, test projects and references as in the shared blueprint.
2. Implement Identity/organization mappings and the first migration. Prepare application to a disposable SQL database for Day09; do not apply now. Make test initialization explicitly allowlist its target.
3. Build account/organization commands, shared audit transaction support and permission resolution. Add the responsive shell and required account screens.
4. Wire cookie validation, reset/MFA flows, anti-forgery, safe errors and structured logging. Test denial routes before adding business data.
5. Implement validation/publish scripts and source-host CI when a host is selected. Produce a runnable artifact and development configuration template without secrets.
6. Record hosting alternatives/access needed for Day 02; do not purchase a service. Demo with distinct role accounts.

## Acceptance and failure checks

- [ ] Fresh clone/setup reaches login using documented commands and migrations.
- [ ] Anonymous protected URL exposes no content; Employee cannot manage accounts via direct POST.
- [ ] Existing session fails on the next protected request after disable, password reset or role removal.
- [ ] Newly privileged user is challenged for MFA; expired/replayed reset fails; last-admin safeguard works.
- [ ] Missing anti-forgery token fails and produces no account mutation.
- [ ] Account/role writes and audit roll back together on injected failure.
- [ ] Real SQL integration tests and relevant Web tests pass; no secret appears in tracked files/logs.

Run the available tests through `scripts/build/validate.ps1` once created. Preserve test reports, migration SQL and demo outcome as G01 evidence. G01 SQL acceptance remains deferred; it does not block B02 construction.

## UI contract — Authentication

26 November 2026. Cumulative source implementation on U02. No SQL migration, seed data, new package or production identity-service change. The shared authentication shell now uses a branded context column on wide screens and compact brand header at 900px and below. The form surface is capped at 512px, with 48px main actions and 16–32px inner spacing; 320px layout is a test target, not a verified runtime result. `auth.css` is loaded only by `_AuthLayout`, not the operational shell.

## Workflow contract

- Login: username and password retain names, autocomplete, constraints and native POST/CSRF. Optional password reveal never persists data; remask on submit and history restoration. Clear managed-account and reset-token guidance.
- Password change/reset: preserve existing requirements and redirects, clear secrets after failed POST, add non-sensitive one-time success notice at login via TempData. Reset token remains masked. No password policy or token lifetime change.
- MFA verification: two independent native POST forms submit only their respective credential. Both carry the sanitized local return URL, use distinct HTML IDs, and are protected by existing antiforgery. With JS the inactive form is hidden and its secret cleared on mode switch; without JS the recovery disclosure offers its own submit button. Failed recovery returns to that method without echoing the input. The Web input model permits absent authenticator code, passing an empty string to the existing service when using recovery. No service-side bypass or changed MFA rule.
- Enrollment: prepare → verify → save codes; GET continues to be read-only and enrollment begins by existing protected POST. QR geometry is generated locally from `MfaSetup.Uri` via the existing transitive QRCoder package. Inline SVG contains numeric path data, no external network request, new endpoint, data URI, raw HTML or CSP change. Manual key is always available. The QR and key are concealed by native disclosures and excluded from print; this is not a security boundary against access to the DOM. Existing no-store response policy remains intact.
- Recovery codes: explicit checkbox acknowledgment before native GET navigation to login. The checkbox is unnamed; no code or acknowledgment value is placed in the URL. This is a local UX safeguard, not a server-side authorization requirement. Existing enrollment signs out the user; codes are not persisted or regenerated by the UI.
- Fresh sign-in and denied pages: clearly explain the next step and preserve existing POST sign-out and HTTP 403 semantics.

## Verification and next task

Run `node scripts/ui/authentication.test.cjs` alongside U01/U02 scripts, then `dotnet test NIAWMS.sln` using .NET 10 SDK with locked dependencies. Verify real rendered views in an isolated environment: keyboard access, no-JS MFA recovery, 320/390/768/1024/1440 widths, QR scan with authenticator, no-store/CSP, password manager and OTP paste, actual successful/failed auth transitions, session invalidation, and CSRF. Use synthetic accounts only. Runtime and SQL acceptance remain open. Next: U04 role-specific dashboards. See evidence (historical reference excluded).

## UI contract — Administration

Source implementation, 26 November 2026. Runtime acceptance pending.

- Accounts uses a read-only, native table directory with username/role search, active/disabled filter, loaded totals and 20-row pages. The selected-account editor renders just one operation: access, password reset, or MFA reset. The create editor is separate. GET parameters `mode`, `selected`, `search`, `state`, `page` select the presentation only; mutations still use existing POST actions.
- Organization has separate department and employee directories, search by code/name (employee search also includes loaded department name), state filter and 20-row pages. Dedicated create/edit screens reuse the existing editor partials. Employee save redirects to the employee directory. Missing selected records offer directory recovery.
- The existing service returns up to 100 accounts, 100 departments and 100 employees. Filtering/pagination applies to these loaded snapshots, not full database searches. Totals are labeled accordingly. Existing ordering is preserved. Returning from an editor resets the directory filters. True server-side database pagination would require a separate read-contract change.
- Role changes, credential recovery, employee account links and department rules remain authoritative on the server. Independent identity verification remains mandatory for MFA reset; its acknowledgment is never prechecked after failure. Passwords are not echoed after failed creation. Token disclosure remains explicit and no-store. No new security rule, database schema, seed data, or production dependency. The existing administration service does not expose row versions; no new concurrency guarantee is asserted.
- Existing POST validation, anti-forgery and shared pending-state behavior remain. Errors map to the specific selected editor. Successful changes use existing confirmation messages. Security audit table and report functionality are reserved for U15.
- Accessibility: native table semantics, labeled scroll regions and inputs, explicit current tabs, focusable role groups, field errors and responsive filters. Browser/screen-reader testing pending.

Verification: U14 evidence (historical reference excluded). Next: U15 reports, audit and consistency presentation.
