# Namespace ownership

Namespace declarations in production source follow the project and folder path, except the two non-namespaced files (Web Program and Infrastructure assembly attributes) and five persisted Domain entities below. Tests and preview keep their own existing project namespaces.

| Area | Current namespace pattern |
|---|---|
| Requests and Custody application | `NIAWMS.Application.Requests`, `NIAWMS.Application.Custody` |
| Shared application contracts | `NIAWMS.Application.Common.{Abstractions,Auditing,Authorization,Pagination,Transactions}` |
| Organization DTO and directory | `NIAWMS.Application.Organization` |
| Persistence adapters | `NIAWMS.Infrastructure.Requests`, `NIAWMS.Infrastructure.Custody` |
| Shared infrastructure | `NIAWMS.Infrastructure.Common` and its Auditing/Transactions subnamespaces |
| MVC view models and helpers | `NIAWMS.Web.Features.<Feature>`, `NIAWMS.Web.Components.<Component>` |

`RequestPerson` is now organization-owned; `IPeopleDirectory` no longer imports the request namespace. The DI alias and query behavior are unchanged. This is a source-level compatibility break for external consumers of the old qualified types; rebuild and update consumers. No binary compatibility promise is made.

## Persisted entity exceptions

`ApprovalDecision`, `EquipmentRequest`, `AssetCustody`, `Checkout`, and `ReturnRecord` retain `NIAWMS.Domain.EquipmentOperations`. Their file paths are already feature-oriented. The migration designers and model snapshot reference their original qualified names. Do not rename these CLR types or rewrite historical migrations without an approved EF model comparison and migration strategy. All migration bytes are unchanged in Checkpoint 07. No schema change is intended, but EF equivalence remains unverified until compilation.

## Verification

Run `python scripts/quality/check-namespace-alignment.py` and the standard verification runner. `NamespaceModelCompatibilityTests` checks the five EF entity identities and pending-model-change status without connecting to SQL; it passed with the current Release candidate on 10 December 2026. The source guard also passes on Windows after normalizing exception paths to POSIX form. The owner waived unavailable Checkpoint 05/06 builds; current model/snapshot compatibility does not establish historical compiled equivalence. Full SQL/operational acceptance still applies. See [current local evidence](../release/checkpoint07-local-integration.md). The source guard is not a compiler or type resolver.

See [current acceptance](../release/revision7-acceptance.md) and [namespace map](../release/checkpoint07-namespace-manifest.json).
