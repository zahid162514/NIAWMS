# Repository guidance for Codex

## Find the work

- Read `docs/IMPLEMENTATION_STATUS.md`, then `docs/release/revision7-acceptance.md` and relevant module specifications. For documentation-only requests, edit the requested documents without starting implementation.
- Use `docs/README.md` as the documentation index. Keep current requirements/designs in their subject folders and current acceptance evidence in ignored artifacts or current evidence records. Historical documents in the separately retained evidence ZIPs are reference-only. Do not treat them as current task instructions or restore historical tooling.
- Feature scope is frozen. Revision 7 authorizes bounded maintainability work and completion of existing database/integration requirements. On 10 December 2026 the owner waived the Checkpoint 05/06 build prerequisite because those archives are unavailable, and authorized fresh local SQL Express development/test databases. Historical checkpoints remain unverified; do not claim baseline equivalence. Validate the current candidate with locked Release builds, offline tests and isolated SQL tests before release. Preserve the five persisted Domain entity namespace exceptions documented in `docs/architecture/namespace-ownership.md` until a reviewed EF model comparison and migration strategy establish safety. All required G/L gates still block launch.
- The original business source is `docs/requirements/NIAWMS_MVP_Requirements_Roadmap.md`. Shared design/security/release contracts are `docs/architecture/MVP_TECHNICAL_BLUEPRINT.md`, `docs/security/MVP_SECURITY_PLAN.md` and `docs/release/MVP_ACCEPTANCE_AND_LAUNCH.md`.
- Consolidated feature specifications retain historical proposed paths and illustrative snippets, not evidence of existing code. Inspect the actual tree and current tests before making changes. Keep status synchronized with reality.
- Follow the user's latest scope and authorization. Make routine technical choices independently; record material changes in the current checkpoint report and relevant feature specification. Resolve contradictory scope or business authority with the owner while continuing unrelated work.
- On 10 December 2026 the owner additionally requested a substantial synthetic seed and a running local application, and explicitly allowed the current Windows SQL operator account temporarily for localhost demo testing. Use only the guarded development data tool and `Niawms_Development`; no startup seeding, shared passwords, MFA bypass, real pilot data or network deployment is authorized by this exception. Restricted runtime identity separation remains mandatory for pilot use.

## Implementation boundaries

- Target .NET 10 LTS, MVC/Razor, EF Core and SQL Server; verify/pin serviced versions when building. Domain has no EF/ASP.NET dependency. Application contains use cases and authorization. Infrastructure owns persistence/adapters. Web handles presentation and composition.
- Build one module at a time, including UI, persistence implementation, validation, authorization and meaningful offline tests. Synthetic adapters belong to test/preview hosts only; production has no fake-authentication or database-failure fallback. Track build readiness separately from real database acceptance.
- Keep serialized custody separate from quantity stock. At most one open custody per asset. Approval does not reserve equipment. Service faults must not erase custody.
- All stock/custody changes, success audit and operation receipt commit atomically. Enforce database uniqueness/check constraints and concurrency, not just UI checks. Posted ledger/audit records are not edited or deleted by the application.
- Never trust submitted actor, role, department, state or ownership. Enforce current actor and record scope in application commands/queries. No public registration, raw entity binding or mutations through GET.
- Use synthetic fixtures. No credentials, real personnel imports, backups or tokens in Git/logs/chat. Keep runtime DB rights separate from migration rights.

## Verification and handoff

- SQL Server integration tests must prove transactions, rowversion and filtered indexes. In-memory providers cannot satisfy those gates. Isolate/allowlist test databases; never reset a production database.
- Once implemented, `scripts/build/validate.ps1` is the primary validation entry point. Use the current acceptance checklist; do not report it as run without actual results. Test failures and unavailable prerequisites remain visible.
- Record actual commands/results, migration effects, decisions and remaining work in `artifacts/quality/` and the current release checkpoint record. Update `docs/IMPLEMENTATION_STATUS.md` with the next concrete task. No fabricated PASS entries or fake deployment evidence.
- Keep API names, contracts, schema constraints and current feature docs consistent when implementation changes. Snippets illustrate intent and need integration/testing; they are not preapproved production code.
- Deployment scripts must target an explicit environment and match the reviewed artifact/migration. Prepare release evidence before any outstanding operational sign-off. Existing user authorization continues to apply; do not add redundant permission checkpoints.

This file is short repository guidance; current tasks live in the Revision 7 acceptance and roadmap documents. Codex recognizes `AGENTS.md` as repository instructions. [Official guidance](https://learn.chatgpt.com/docs/agent-configuration/agents-md).
