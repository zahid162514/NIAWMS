# Revision 5 / U02 — Workspace shell, navigation and breadcrumbs

U02 extends U01 without changing controllers, application/domain services, routes, database, authorization policies, migrations or configuration. The new `WorkspaceNavigation` presentation model derives visibility from existing role-permission families; it is not an authorization boundary.

## Navigation and interaction contract

- Workspace overview: existing Reports dashboard for business roles and Home access workspace for administrator-only roles.
- Operations: issue equipment, find issue/return, receive stock, request equipment and department approvals when permitted by existing role rules. The handover link opens existing custody lookup, not a transaction. The tag lookup opens the existing asset lookup, not a new search engine.
- Equipment, quantity inventory, reporting, setup and administration groups preserve existing destinations. Reporting opens the existing scoped asset report; other report kinds highlight the parent without claiming that exact page. A full report hub remains U15 scope.
- Role combinations use a union of destinations. Account menu includes username, role(s), password/security and native anti-forgery POST sign-out; synthetic preview excludes real account actions.
- Header breadcrumbs identify workspace location. Existing record paths retain their filtered return URLs; stock, custody and administration tabs share centralized route mapping. Current page and parent active styling are distinct.

| Width | Shell |
|---|---|
| 1024px+ | 248px sidebar, optional 72px icon rail, 64px minimum header |
| 768–1023px | Native tablet disclosure |
| Up to 767px | Role-specific bottom navigation, More disclosure, 48px minimum touch navigation height |

Desktop rail preference stores only a local boolean; storage denial falls back to memory. Native navigation works with JS disabled. Existing Escape handling and new outside-pointer, exclusive-disclosure and breakpoint logic support progressive enhancement. Print chrome remains excluded. No new dependencies or production data.

## Local acceptance

Run `node scripts/ui/design-foundations.test.cjs`, `node scripts/ui/workspace-shell.test.cjs`, then `dotnet test tests/NIAWMS.Web.Tests --filter FullyQualifiedName~WorkspaceNavigationTests` and the full solution tests using the repository SDK. Use the existing preview host per `docs/operations/preview.md` and inspect 320/390/768/1024/1440px, all roles, multi-role navigation, direct links, keyboard and focus behavior, rail persistence, account boundaries, print. Verify real sign-out and record authorization in the authorized local runtime. C# tests and live browser checks remain unexecuted here.

Next: U03 — authentication, MFA and recovery.
