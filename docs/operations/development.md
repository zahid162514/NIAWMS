# Development and SQL setup

Current Revision 7 checkpoint 07: Release build and 585 offline tests pass on this Windows PC. See [current evidence](../release/checkpoint07-local-integration.md) for SQL results and remaining work. The separate [synthetic preview](preview.md) uses port 7343; the real app uses port 7243.

For the now-seeded SQL-backed localhost demonstration, use the [local demo guide](local-demo.md). It has generated DPAPI-protected account credentials, real MFA, a guarded seeder and start/stop scripts. The temporary operator-account exception is owner-authorized for this synthetic localhost run only; it does not resolve pilot identity separation.

## Run without a database

The login page, minimal liveness endpoint, compilation and non-SQL tests work without SQL Server. Sign-in, account administration, bootstrap and migrations require a SQL database; there is no fake-login fallback.

Install SDK 10.0.405 (compatible patch versions per `global.json`); application/EF packages and the EF tool are pinned to 10.0.16. The repository helper uses the local `Niawms/sdk` directory if available or `dotnet` on PATH:

```powershell
. .\scripts\development\dotnet-env.ps1
dotnet restore NIAWMS.sln --locked-mode
.\scripts\build\validate.ps1 -WithoutSql
dotnet run --project src/NIAWMS.Web -c Release --launch-profile https
```

Open `https://localhost:7243/Account/Login`. The SDK creates a development certificate; if your browser does not trust it, run `dotnet dev-certs https --trust` locally and follow the Windows trust prompt. Authentication cookies require HTTPS. `/health/live` is a minimal unauthenticated liveness response; it does not claim database readiness.

`-WithoutSql` explicitly reports partial verification. Running `scripts/build/validate.ps1` without that switch requires a SQL target and never silently skips integration tests. Logs/test reports/publish outputs are local ignored artifacts.

Downloaded ZIPs can carry Windows Internet-zone markers. Review the repository scripts before unblocking those specific files and `.config/dotnet-tools.json`; do not change machine-wide execution policy. This session used a process-scoped PowerShell execution-policy override for reviewed scripts. Node/Python/browser dependencies are also required for the separate source/browser verification runner.

## Configure SQL for integration

The owner authorized the local `.\SQLEXPRESS` instance and fresh development/test databases, and selected this PC as the intended pilot host on 10 December 2026. The discovered SQL Server 2022 Express is RTM and needs servicing before pilot use. See [database setup](../data/database.md) and [host prerequisites](deployment.md). LocalDB is another real development engine, not installed by the NuGet client package. No paid service has been created.

Store the application connection in .NET user secrets or a protected environment setting. Never commit a password or paste one into chat. Example below uses Windows integrated authentication and placeholders, not a live credential:

```powershell
. .\scripts\development\dotnet-env.ps1
dotnet user-secrets set "ConnectionStrings:Niawms" "Server=YOUR_DEV_INSTANCE;Database=Niawms_Development;Integrated Security=true;Encrypt=true;TrustServerCertificate=false" --project src/NIAWMS.Web
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project src/NIAWMS.Web -- --migrate
dotnet run --project src/NIAWMS.Web -- --bootstrap-admin
```

Use a trusted SQL TLS certificate. If a dedicated local-only development instance uses a self-signed certificate, `TrustServerCertificate=true` may be used explicitly in that local configuration only; it is not the production default.

`--migrate` uses the explicitly configured database and requires schema rights. It is a separate operator command, never a web-startup migration. Inspect `artifacts/migrations.sql` and target before invoking it. The initial migration does not touch any existing database until the operator runs it.

Bootstrap prompts privately for the initial password, requires 14 characters and refuses to run once any account exists. No password is seeded in source. First sign-in forces a different personal password; then enroll a time-based authenticator using the setup key and save the displayed one-use recovery codes. Sign in again with MFA before accessing administration.

Create active departments/employees before business accounts. Choose the employee on the account form; the server verifies the link and role set. Admin authority does not grant stock/approval powers. The account list is bounded to 100 for the small pilot; audit is paginated at 25. Organization edits are serialized in transactions, and history is retained.

## SQL integration verification

Configure `NIAWMS_TEST_CONNECTION_STRING` securely for a **fresh, non-existing** database named `Niawms_Test_` plus a unique suffix. Set `NIAWMS_TEST_ALLOWED_SERVER` to exactly the SQL server from that connection string. The test refuses an existing database or mismatched name/server; it creates and retains its new database for review, never drops another database.

Run `scripts/build/validate.ps1` for the complete suite. The prepared SQL scenarios check Identity/catalog plus Day03 receipts/issues Day04 transfers/counts/adjustments, Day05 requests/department decisions Day06 checkout/custody/inspected returns and Day07 maintenance/inspection/exceptions: replay races, competing stock changes, first-balance creation, injected rollback before commit, stale/zero counts, independent review constraints, request owner/department scope, approve/cancel races, null-balance request replay, filtered posting uniqueness, master guards, filtered open-custody uniqueness, return fault/inspection rollback, cancel/issue races, fixed-clock asset touches, fault/checkout/clearance contention, null-safe service inspection/closure constraints and restricted runtime grants. These checks are not run during offline construction. Additional manual SQL-backed sign-in/MFA/recovery and runtime-principal checks are required for G01; a passing isolated smoke test alone does not establish all security gates.

## Runtime, key and recovery setup

Use a separate runtime database principal. Review `scripts/database/runtime-permissions.sql` after migrations. Use SQLCMD mode with an explicit database and matching TargetDatabase variable; the script refuses a mismatched target. Add only the explicitly provisioned runtime user to that role. Bootstrap/migrations use operator credentials, not runtime credentials. The current Windows operator is SQL sysadmin; the actual restricted Windows runtime account remains to be supplied. Integration-fixture permission results are recorded separately from actual host-account acceptance.

Windows data-protection keys are protected with DPAPI. Default development keys persist in the user profile. For a host, configure `DataProtection__KeyPath` outside publish directories, limit filesystem access to the service identity/recovery owner and verify restart/restore. Non-Windows production needs an approved protected key provider before deployment. Do not treat this local setup as a production hosting configuration.

Lost MFA: use a stored one-use recovery code, or another administrator verifies identity and performs an audited reset. Sole-admin emergency recovery is an offline `--recover-admin` command requiring an elevated Windows operator console and the operator database configuration. It resets MFA/lockout, revokes sessions and displays one 30-minute password-reset token in the private operator console. Use that token through the normal reset form, choose a new password, and enroll MFA again. Keep the token out of logs/chat. No public recovery bypass is available.

## Publish and hosting decision

`scripts/release/publish.ps1` creates local publish output and idempotent migration SQL. It deploys nothing. This PC is the owner-selected pilot host; service identity, trusted network HTTPS, scheduling/backups and operational ownership remain prerequisites. A private GitHub repository is referenced by the project, but this extracted workspace has no `.git` metadata. CI configuration is checked in; no external CI execution is claimed. See [deployment](deployment.md).




