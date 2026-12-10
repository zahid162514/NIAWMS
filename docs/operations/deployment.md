# Deployment and local host preparation

The owner selected **this Windows PC** on 10 December 2026. This is a host decision, not a completed pilot deployment. See [current local evidence](../release/checkpoint07-local-integration.md). All G/L gates still apply.

## Current target and unresolved setup

Local SQL is `.\SQLEXPRESS` with Windows authentication. The operator account has SQL sysadmin rights. Before running a real pilot, choose a separate Windows account/service identity for the application, grant its database user only `niawms_runtime`, and verify real application writes and denied DDL/history changes under that identity. Do not remove the operator's rights or enable mixed SQL authentication merely to work around this separation.

SQL Server 2022 Express was found at RTM build `16.0.1000.6`; install and verify a current supported security update before pilot use. SQL Agent is unavailable for Express backup scheduling; arrange Windows Task Scheduler or another approved scheduler and test an actual run. The host must remain available during agreed working hours, with Windows/security updates, restricted inbound access and a backup destination separate from this PC.

Local `https://localhost:7243` is suitable for workstation development. Other users/phones need an agreed hostname, trusted HTTPS certificate, network/firewall scope and matching `AllowedHosts` / `App:PublicBaseUrl`. Do not use a localhost QR label as proof of phone acceptance. IIS/service configuration is pending the runtime identity and network decisions; no live service or firewall rule has been installed.

## Configuration

Store actual values in protected environment settings or development user secrets; never commit credentials or copy them into evidence.

| Setting | Purpose |
|---|---|
| `ConnectionStrings__Niawms` | Runtime database connection under restricted identity |
| `App__PublicBaseUrl`, `AllowedHosts` | Approved HTTPS origin and host allowlist |
| `DataProtection__KeyPath` | Persistent key directory outside publish; Windows DPAPI protection and restricted ACLs |
| `Operations__ReadOnly` | Reject unsafe HTTP methods and import apply |
| `Operations__MaintenanceMode` | Stop ordinary HTTP traffic during controlled maintenance |
| `Imports__Enabled` | Default false; enable only for a reviewed maintenance import |
| `ASPNETCORE_ENVIRONMENT` | Development locally; Production for a reviewed hosted pilot |

Verify key access through restart and recovery under the actual service identity. DPAPI key recovery may depend on that identity/profile/machine; copying the key directory alone is not evidence of a usable recovery path.

## Release sequence

1. Run `scripts/build/validate.ps1` with a fresh, allowlisted SQL test target. Preserve current reports and resolve failures. Run source/browser, rendered UI, security and dependency checks on the same source candidate.
2. Complete hosting, source-data, backup/recovery, workload, physical-device and named UAT gates. Prepare candidate-matching evidence before owner operational sign-off.
3. Use `scripts/release/publish.ps1` to produce local publish output and idempotent migration SQL. Review/hash both and run the published-asset checker. Local output does not deploy anything.
4. Identify the exact target and prior artifact. Drain writes/imports, enter maintenance/read-only mode and record a recoverable pre-change checkpoint. Apply only the reviewed migration using the migration identity. No migration runs automatically at web startup.
5. Configure/run the approved artifact with the restricted runtime identity and persistent keys. Verify trusted HTTPS, minimal liveness, login/MFA, scoped reads, one authorized transaction and reconciliation. Bootstrap the first administrator in a private operator terminal; passwords and recovery material never enter logs/chat.
6. Load approved pilot data through the authenticated loader, reconcile, then re-enable access only when L01-L11 and post-deployment L12 are satisfied. Record the actual final state. Failed smoke checks keep writes stopped and invoke the reviewed recovery decision.

No production migration, import, account password or deployment is inferred from a passing local test. Use [recovery](recovery.md), [support](support.md), [user guide](user-guide.md) and the [authoritative launch checklist](../release/MVP_ACCEPTANCE_AND_LAUNCH.md).
