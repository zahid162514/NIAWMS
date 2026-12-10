# Pilot import acceptance record

Status: **REAL PILOT IMPORT NOT RUN**. Current isolated SQL INT13/14 tests exercise synthetic import apply/replay/rollback/resume/source-key races and scoped reconciliation; see [actual evidence](../release/checkpoint07-local-integration.md). No owner-approved personnel/asset/opening-stock source was supplied or imported. Do not interpret synthetic test evidence as pilot data approval or complete G08 acceptance.

The owner-requested demonstration dataset is now populated separately through actual application services in `Niawms_Development`, with clean reconciliation; see [seed/run evidence](../release/checkpoint07-seeded-app.md). It is synthetic fixture generation, not an approved pilot CSV import, and must remain distinct from real inventory/personnel acceptance.

On Day09 record the isolated target/server/version, reviewed artifact and migration hashes, authorized source owner and protected source location, file SHA-256/source namespace, operator identity, dry-run row counts/error codes, applied/replayed counts and batch IDs, expected/actual per-item/bin quantities with units, asset counts and all four consistency-check totals. Keep personnel, credentials, raw CSV rows and unnecessary identifiers out of source control. Link actual SQL test evidence, resolve every rejected/ambiguous record, and explicitly separate synthetic rehearsal from verified pilot data.

Local SQL Express version/access and fresh development/test databases are verified; this PC is the selected pilot host. Restricted runtime account, SQL servicing/host setup, owner approval of actual source data, retention, support ownership and recovery objectives remain outstanding.
