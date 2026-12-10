# Current verification and staging workload

## Running verification

From repository root (Python 3 and Node required; Playwright/Chromium for browser checks):

```sh
python scripts/quality/verify.py
python scripts/quality/verify.py --browser
python scripts/quality/verify.py --runtime without-sql
```

Start the existing preview separately using `scripts/development/preview.ps1`, then run `python scripts/quality/verify.py --preview`. Only use the preview smoke test with the synthetic host, not production. The optional `--runtime with-sql` requires the same isolated/allowlisted SQL configuration as `scripts/build/validate.ps1`. PowerShell and dotnet must be on PATH. Results default to ignored `artifacts/quality/results.json`. The Python runner is a convenience entry point; it does not replace the PowerShell validation script.

### Proposed staging workload

Use only an authorized isolated staging environment and 20 separately authenticated read-capable test users. The operator provides a private JSON array of Cookie header strings in an ignored `artifacts/` directory, never in source, chat or logs. Use short-lived test sessions, revoke them and delete the file after testing. Do not use real personnel credentials. No TLS bypass. Example command (replace placeholders with your actual approved staging configuration):

```sh
python scripts/quality/read-performance.py --origin https://staging.example --allow-host staging.example --sessions artifacts/staging-sessions.json --assets 5000 --movement-lines 100000 --hardware "verified staging configuration" --confirm-isolated-staging
```

Defaults: 20 reader threads, five minutes per reader; each cycles asset register, asset search (`CAM`), stock balance list and movement list. Replace dataset count arguments with verified actual counts; the script does not create or verify the database. The operator should ensure search data is representative. The thresholds require every route to receive at least one successful request, no errors and p95 <=2,000 ms. The tool's threshold result is not a release sign-off. The workload was not executed here; no latency improvement is claimed.


The workload remains pending. See [current local evidence](../release/checkpoint07-local-integration.md) for current compiled preview/browser results. The source-level `check-people-directory.py` guard replaces the temporary source freeze. The [Checkpoint 05 manifest](../release/checkpoint05-cleanup-manifest.json) is historical evidence only; the Checkpoint 05/06 ZIPs are unavailable, and the owner waived their build prerequisite on 10 December 2026. Neither is a tested rollback artifact. `--browser` includes the foundation HTTP fixture and the three standalone browser suites. A browser-policy block is not a pass.

## Publish verification (after actual publish)

From the repository root, after the reviewed publish/migration process has produced `artifacts/publish/` and `artifacts/migrations.sql`:

```sh
node scripts/ui/check-published-assets.cjs
```

The checker compares published static assets to the actual source, checks the bundled font hash and excludes preview/test-support filenames; it records the web assembly and migration SQL hashes in `artifacts/quality/published-assets.json`. It is not an offline or release-acceptance substitute. Do not create dummy published output to make this gate pass.
