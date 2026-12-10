# Revision 5 release acceptance checklist

**Binding UI acceptance requirements carried forward from Revision 5.** The table records historical Revision 5 results only; use [current acceptance](revision7-acceptance.md) for current evidence. Deployment remains NO-GO.

| Gate | Current state | Required next evidence |
|---|---|---|
| Static + mocked UI regressions | PASS (533 checks) | Retain machine-readable evidence |
| U16/U17/U18 standalone Chromium | PASS (89 checks) | Actual rendered MVC pages still required |
| U18 token contrast | PASS (14 pairs) | Check full rendered pages, including states |
| Original U01 HTTP browser fixture | BLOCKED | Rerun `python scripts/ui/design-foundations.browser.py` outside restricted browser environment |
| .NET 10.0.404 locked restore, Release build, Domain/Application/Web tests | BLOCKED: SDK unavailable | Run `./scripts/build/validate.ps1 -WithoutSql` on a supported workstation with PowerShell and pinned SDK |
| SQL integration and G01–G08 | NOT RUN | Allowlisted isolated SQL target, separate runtime/migration identities; run `./scripts/build/validate.ps1` with approved test configuration |
| Real MVC preview | NOT RUN | Run `./scripts/development/preview.ps1`; capture actual screens at desktop, tablet, 320/390px phone, 200% zoom and 400% reflow |
| Manual accessibility | NOT RUN | Keyboard-only journeys, assistive technology labels/status, contrast for every state, focus not obscured, zoom/reflow, forced colors, reduced motion |
| Real camera and print | NOT RUN | HTTPS pilot phone, permission denied fallback, scan physical printed labels, verify exact asset and complete checkout/return; review report and label print output |
| Performance | NOT RUN | Follow proposed staging workload from MVP acceptance: 5,000 assets, 100,000 movement lines, 20 concurrent readers for 5 min; p95 common list/search ≤2s, zero unexpected errors; record hardware/data |
| Security and recovery | NOT RUN | Scope/tampering/session/MFA/CSRF, idempotency, lost-response, concurrency, SQL grants, secret/dependency scans, backup/restore rehearsal |
| UAT and release sign-off G09/G10 | NOT RUN | Named pilot participants, actual results and approved launch decision |

## Actual MVC journey matrix

For each permitted role (Administrator, Warehouse manager, Warehouse operator, Department manager, Employee, Auditor), exercise its visible navigation, and separately verify unauthorized direct routes. Test sign-in, password reset/change, MFA, dashboard, empty and populated directories, long record text, filtering, pagination and selected-entity retention. Complete asset registration and QR labels, setup, draft/search/submit, independent review, checkout and inspected return, receipt/issue/transfer, counts/adjustments with independent review, fault inspection/closure/clearance, account/organization operations, audit and reports. For mutations verify validation, conflict, uncertain outcome, retry of the original key, server-confirmed receipt, and the actual database state. Do not use real pilot records until authorized.

## Reproduce offline checks

From repository root with Node, Python, Playwright and Chromium available (Checkpoint 03 command update; historical results above unchanged):

```powershell
python scripts/quality/verify.py --browser
```

The U18 fixture embeds the existing local font and inlines actual frontend resources; it makes no authenticated HTTP requests or business mutations. The print API is stubbed for invocation tests; physical printing is not tested. Browser binaries and font delivery on deployed pages are not verified by this fixture. Record failures, blockers, environment and dated artifact identity before changing the release decision.
