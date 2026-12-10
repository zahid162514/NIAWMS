# Current release preparation record

Date: 10 December 2026. State: **SOFT_FORMS_LOCAL_APP_RUNNING / NOT_READY_FOR_PILOT**. This is not a deployment or release approval. Current evidence is in the [softer forms report](../release/checkpoint07-soft-forms.md); the prior form/table, seed/run and initial-integration inventories are retained as historical evidence.

| Field | Actual state |
|---|---|
| Candidate / commands / findings | [Softer forms report](../release/checkpoint07-soft-forms.md) and [current machine summary](../release/checkpoint07-soft-forms-verification.json) |
| Implementation inventory hash | See current machine summary and `artifacts/quality/soft-forms-candidate-files.json` |
| Commit / external CI | Private [zahid162514/NIAWMS](https://github.com/zahid162514/NIAWMS), `main`; initial source commit `9fec8d7e394cf03e4ebaa5fbe29f878e39ea7eb7`. [Hosted verification](https://github.com/zahid162514/NIAWMS/actions/runs/48540664020) started and was in progress at publication; success not yet claimed. Publication-note commits may follow without implementation changes |
| Published artifact hash | NOT PRODUCED; no deployment artifact acceptance claimed |
| Last migration | `20261115192629_ImportProvenanceAndReportIndexes` |
| Generated migration SQL SHA-256 | `a01cc7df10e139cf8e5549dee98fb46aef287279761c76bc2bd735ecfe087549` |
| Runtime test run | `1d6f0c7dbf404260a59478f0bb46baf4`; 585 offline tests passed, no skips. Eight SQL suites passed on prior seed run `ef0d0d5b9d7348f08a6e2ad08a931811`; not rerun for this CSS candidate |
| Source/browser | 27 current source/browser suites (1,284 assertions), 69 public sign-in/reset checks, and 94 operational cases / 464 checks passed. Prior 123-check posting and compiled-preview results retained separately |
| Development database | Local SQL Express; eight migrations / 31 tables / runtime role; 17 synthetic accounts, 240 assets, 226 movements and clean reconciliation |
| Pilot host | Owner selected this PC; restricted runtime identity, serviced SQL and trusted host configuration pending |
| Approved real import source | NOT SUPPLIED / NOT LOADED |
| Scheduled backup / restore / rollback | NOT DEMONSTRATED |
| Named UAT / operational sign-off | NOT RUN / NOT GIVEN; see [UAT record](uat.md) |

The owner authorized temporary use of the Windows SQL operator identity only for the running synthetic localhost demo. Demo credential viewing is private and DPAPI-protected; see the [demo guide](../operations/local-demo.md). The owner approved Windows certificate trust; strict HTTPS login/liveness checks pass without a certificate bypass.

Keep ignored raw reports and migration SQL with the exact implementation inventory. A later implementation change invalidates affected results; update candidate identity and rerun those checks. All mandatory gates remain binding.
