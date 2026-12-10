# Backup, restore and rollback

Status: procedure prepared for the selected local Windows/SQL Express host; scheduled backup, isolated restore and rollback have not yet been demonstrated. G09/L07 remain open. Proposed RPO <=24 hours and RTO <=4 hours require owner acceptance; do not describe them as achieved.

## Preparation

Name a recovery operator and approve a protected backup destination separate from this PC, retention, alert route and key-recovery access. SQL Express has no SQL Agent scheduling; use a reviewed Windows scheduled task or an approved external scheduler. The SQL service needs write access to the backup destination and the recovery operator needs restore/key access. Keep those rights separate from the web runtime role.

Use supported SQL backup/restore tooling against explicitly named databases. A scheduled full backup must actually complete, and failure/staleness alerts must reach the support owner. Backup file existence or `RESTORE VERIFYONLY` alone does not demonstrate recovery. Never commit `.bak`, key files, account secrets or real source exports.

## Isolated rehearsal

1. Record the candidate/migration/configuration identifiers and a reconciled synthetic checkpoint: assets, open custody, audit/receipt counts and each item/bin balance. Record backup start/completion and the checkpoint time.
2. Restore the selected backup to a **new isolated database**, with separate database/file targets. Inspect backup file metadata and logical filenames first. Do not overwrite the source, production database or its physical files; do not use an automatic destructive restore/down migration.
3. Configure an isolated application endpoint and restricted runtime identity. Recover the protected data-protection keys/configuration under the intended Windows identity. Keep the recovered instance inaccessible to ordinary users until explicitly selected for service.
4. Verify actual login/password/MFA, current account scopes, asset/custody/audit histories, ledger and all four reconciliation indicators. Perform a designated synthetic transaction and verify atomic results.
5. Record commands/operation IDs, database identifiers, backup checkpoint age, elapsed time until verified service, expected/actual counts, operator and defects. Compare observed RPO/RTO with the accepted objectives. Verify restart and that failure alerts reach the named owner.

## Application rollback

Retain the prior reviewed artifact, compatible configuration and migration state. Prove the prior artifact works against the migrated schema on isolated data before relying on application-only rollback. Checkpoint 05/06 archives are unavailable; their build prerequisite was waived, but they cannot be claimed as tested rollback artifacts.

Stop writes and preserve the failed/current database and logs before any operational recovery. Prefer a tested compatible prior artifact or a reviewed forward fix. If restoring would discard accepted transactions, identify them and obtain the owner's recovery decision; reconcile/re-enter them through authorized application commands. Never silently remove later transactions. Keep writes disabled until login/scope/integrity checks and reconciliation pass.

Sole-admin recovery uses the existing elevated Windows `--recover-admin` console operation, with the operator database configuration. It revokes sessions/resets MFA and privately displays an expiring one-use reset token. Complete the normal password reset and MFA enrollment; do not paste the token into a ticket, evidence file or chat.

See [deployment](deployment.md), [support](support.md) and [required gates](../release/required-release-gates.md). A documented procedure is not completed recovery evidence.
