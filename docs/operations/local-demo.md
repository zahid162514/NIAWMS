# Seeded local development application

The owner requested substantial synthetic data and a running real application on 10 December 2026. This uses SQL Server and ordinary Identity/password/TOTP authentication, not the synthetic PreviewHost. The owner explicitly authorized temporary use of the current Windows SQL operator identity **for localhost development only**. A restricted runtime identity remains required for the real pilot.

## Open and sign in

Application: **https://localhost:7243/Account/Login**. The background process binds only to `127.0.0.1` and `::1`; HTTP port 5243 redirects to HTTPS. Do not load real personnel, credentials or stock into this demonstration dataset.

Every demo account has a generated individual password and verified TOTP authenticator. There is no shared/default password or MFA bypass. Open a private PowerShell terminal in the repository and run:

```powershell
.\scripts\development\demo-account.ps1 -UserName demo.manager
```

This displays that account's password, current authenticator code and setup key **only in the private interactive terminal**. Enter the password on the login page, then the current six-digit code on the MFA page. Codes change every 30 seconds; run the command again for a fresh code or enroll the displayed setup key in an authenticator app. Do not redirect this command or share its output in logs/chat/screenshots. It refuses redirected output.

| Username | Role and useful screens |
|---|---|
| `demo.admin` | System administrator: accounts, organization and security audit; no warehouse powers |
| `demo.manager` | Warehouse manager: dashboard, stock/custody/service, independent reviews and reconciliation |
| `demo.reviewer` | A different warehouse manager for independent count/adjustment review |
| `demo.operator` | Warehouse operator: receipts/issues/transfers, handovers, inspected returns and fault work |
| `demo.approver.1` … `demo.approver.6` | Department managers, one per synthetic department |
| `demo.employee`, `demo.employee.2` … `demo.employee.6` | Employees, one per synthetic department; own requests/custody only |
| `demo.auditor` | Read-only global reports/history and reconciliation |

Account material is encrypted with Windows DPAPI for the current Windows user at `%LOCALAPPDATA%\Niawms\development-data\accounts.dpapi`, outside the repository. It also holds the seed operation journal. Do not delete this store to retry a seed; do not copy it into the web root or source control. Changing fixture account passwords/MFA through the UI can make automated fixture checks require operator attention; the seeder does not reset passwords or erase data on replay.

## Dataset

The initial seed contains 17 accounts, six departments, 48 synthetic employees, eight categories, **one pilot warehouse with 16 bins**, 32 catalog items, 240 serialized assets and 64 stock balances. It posts 224 stock movements, 16 physical counts and 16 adjustments using actual application commands. Eight counts and eight proposals are independently reviewed; the others remain visible for review.

There are 84 equipment requests: 12 each Draft, Submitted, Approved, Rejected, Cancelled, Issued and Closed. Twenty-four custody records include 12 open handovers and 12 inspected returns; six damaged returns create faults. Eighteen fault tickets cover open work, inspections and closed/cleared service. All displayed people, tags, references and inventory are explicitly synthetic. Generated audit/receipts commit through the existing transaction boundary.

The browser smoke check adds one designated synthetic receipt of three units each time it is run; replaying that receipt's operation key must return its existing movement. See actual current totals and checks in the [latest UI/workflow verification](../release/checkpoint07-form-table-verification.json) and ignored `artifacts/quality/development-data.json`. The [seed/run evidence](../release/checkpoint07-seeded-app.md) retains the preceding candidate's totals.

## Reproduce

Build using the authoritative validator before starting the host. The local seeder is a separate non-shipping console tool with a strict local server/database allowlist; it never creates/migrates/resets a database or seeds on web startup.

```powershell
dotnet run --project tools/NIAWMS.DevelopmentData -c Release --no-build --no-restore -- --seed --server '.\SQLEXPRESS' --database Niawms_Development
dotnet run --project tools/NIAWMS.DevelopmentData -c Release --no-build --no-restore -- --verify --server '.\SQLEXPRESS' --database Niawms_Development
.\scripts\development\run-local-demo.ps1
```

For a fresh seed it requires an empty, migrated database, then marks it with the generated dataset identity. Subsequent runs must match the protected local journal and database marker. Recorded completed steps are preserved; a complete seed performs verification without adding duplicates. It refuses unknown targets or unmarked existing business data. Multiple seed writers are excluded with a local file lock. No delete/reset option exists.

The launch script uses the specifically authorized temporary operator connection only in the child process environment. It does not save operator connection settings in application configuration or user secrets. Process identity and redacted startup logs are in ignored `artifacts/quality/development-app-*`. To stop the exact recorded application:

```powershell
.\scripts\development\stop-local-demo.ps1
```

It checks the executable/command line before stopping the recorded PID. Stop this host before a rebuild that changes Web assemblies, then restart after validation.

The owner approved the Windows certificate prompt, and strict HTTPS login/liveness checks now pass on this PC without a certificate bypass. On another development PC, run `dotnet dev-certs https --trust` locally and approve its Windows confirmation if needed. This localhost certificate is not the pilot's network certificate. The browser fixture's optional local certificate tolerance does not alter application or Windows trust settings.

## Checks

`scripts/quality/check-development-app.py` signs into the running real application with six separate roles using password and TOTP. It reads allowed/forbidden routes, checks headers/local resources/mobile layout, posts a synthetic receipt, repeats its key, and rejects a missing-CSRF-token POST. It keeps the normal login rate limit enabled and paces logins. Passwords, authenticator keys, cookies and tokens remain in memory; screenshots are taken only on authenticated dashboard/asset pages.

Use the private Python/Playwright environment and `NIAWMS_CHROME` as described in the current evidence. Run only against this specifically seeded localhost target. Automated checks do not establish real pilot approval, production identity separation, device acceptance, backup recovery or UAT.
