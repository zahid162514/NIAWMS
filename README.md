# Nagorik Intelligent Asset & Warehouse Management System (NIAWMS)

Revision 7 checkpoint 07 now builds in Release and passes 585 offline .NET tests. Local SQL integration and host preparation are recorded in the [current checkpoint report](docs/release/checkpoint07-local-integration.md). **Deployment NO-GO** until the remaining security, recovery, device and UAT gates pass. Feature scope remains frozen.

The owner-requested SQL-backed local demo is now seeded with 240 assets, 48 employees and representative stock/request/custody/service history. See the [running demo and private sign-in guide](docs/operations/local-demo.md), [seed verification](docs/release/checkpoint07-seeded-app.md) and [latest sign-in/form refinement](docs/release/checkpoint07-soft-forms.md). Demo passwords and MFA keys are generated per account and encrypted outside the repository; no defaults or authentication bypass exist. Local databases and generated credentials are excluded from Git; a fresh checkout uses the documented setup and guarded data tool.

## Start here

- [Development and SQL setup](docs/operations/development.md)
- [Current status](docs/IMPLEMENTATION_STATUS.md)
- [Release acceptance](docs/release/revision7-acceptance.md)
- [Documentation index](docs/README.md)
- [Database schema and initialization](docs/data/database.md)
- [Deployment](docs/operations/deployment.md), [recovery](docs/operations/recovery.md), [support](docs/operations/support.md) and [user guide](docs/operations/user-guide.md)

## Project structure

| Folder | Purpose |
|---|---|
| `src/` | Domain, Application, Infrastructure, MVC Web |
| `tests/` | Automated tests and shared test support |
| `tools/` | Separate synthetic PreviewHost and guarded development-data console tool (not deployed) |
| `scripts/` | Build, test, preview, publish and current quality tools |
| `docs/` | Current requirements, feature and design references, operational acceptance; historical material in the separate companion archive |

## Build and run

Install the SDK pinned in `global.json`, then use PowerShell from the solution root:

```powershell
. .\scripts\development\dotnet-env.ps1
.\scripts\build\validate.ps1 -WithoutSql
.\scripts\development\preview.ps1
```

Preview: `https://localhost:7343/preview` (synthetic data only). Stop it separately. For the real application, configure local SQL and bootstrap the administrator as described in the [development guide](docs/operations/development.md), then run:

```powershell
dotnet run --project src/NIAWMS.Web -c Release --launch-profile https
```

Real application: `https://localhost:7243/Account/Login`. Do not execute SQL integration against an existing production/demo database. See [SQL handoff](docs/operations/sql-integration.md) and [verification guide](docs/operations/verification.md). `artifacts/` holds ignored local output. No seed data or deployment is implied.
