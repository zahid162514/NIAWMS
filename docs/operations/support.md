# Support and incident handling

Pilot host: this PC, selected 10 December 2026. Named business/workflow owner, technical support contact, backup/recovery operator, coverage hours and alert destination remain **not supplied**. Assign these before pilot access. No unattended monitoring or notification delivery is assumed.

## Daily checks

The assigned operator checks HTTPS/liveness, unexpected server errors, authentication failures, backup completion/age and report reconciliation each working day. `/health/live` proves only process liveness, not database readiness. WarehouseManager/Auditor checks `/reports/reconciliation`; all four mismatch counts must be zero. SQL failure is an unavailable report, not healthy zero inventory.

Diagnostic/security log retention of 90 days and 14 daily protected backups are proposed defaults only. The owner must accept retention for operational records, security logs, imports and backups. Store logs/backups outside replaceable publish output with restricted access; record actual locations in protected host configuration. Business audit is viewed through authorized application screens, not edited as a troubleshooting shortcut.

## Incident response

| Severity | Examples | Action |
|---|---|---|
| Critical | Unauthorized access, stock/custody mismatch, suspected compromise, lost recovery capability | Stop affected writes, preserve evidence, notify the named owner/operator through the agreed channel; decide tested recovery before resuming |
| High | Login/MFA or database outage, failed migration/startup, failed/stale backup | Keep service unavailable or read-only as appropriate; investigate dependency/identity/backup failures and verify recovery |
| Routine | Display error without integrity/access impact, user guidance | Record a reproducible case and resolve through a reviewed candidate |

Capture time with timezone, route/operation, correlation ID, candidate identity, expected/actual outcome and a redacted error. Never collect passwords, session cookies, reset/recovery codes, connection secrets or unnecessary personnel data. Use the same operation key for an uncertain transaction retry; inspect the saved result before starting another operation.

Do not modify posted ledger/audit, delete custody history, grant sysadmin to the application, disable MFA or activate synthetic preview as an outage workaround. For lost MFA, verify the person's identity and use authorized reset/recovery procedures. See [development](development.md) and [recovery](recovery.md).

Close an incident only after the affected authorization/workflow tests, database integrity checks and reconciliation pass on the identified candidate. Record business impact and any recovery-point data loss with the owner. Escalation contacts and response-time commitments remain open until named people accept them.
