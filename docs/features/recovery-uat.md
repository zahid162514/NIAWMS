# Recovery, UAT and controlled launch

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: NOT STARTED. Gates: complete G09 recovery first, then G10 and L01–L12.** Requirements: all included Must FRs and NFRs; original proposal Section15 release criteria. Security: preserve S01–S14 on actual target. Outcome: an evidenced pilot launch or an actionable no-go with the candidate retained in staging.

## Entry conditions and scope

G01–G08 pass for the Day09 integrated candidate. First execute the recovery/hardening procedures retained in the Day09 document and complete G09; only then begin named UAT or deployment. Named workflow participants, verified data, target hosting, recovery/support owner and accepted retention are available. If a dependency is missing, complete the concrete release packet and independent checks; leave the affected gate open. Do not expand scope or call a demo an operational launch.

## Decisions

| ID | Decision | Reason / consequence |
|---|---|---|
| D10-01 | L01–L11 are pre-deployment gates; L12 is post-deployment smoke/handover | Cannot claim the pilot live before verifying the actual release |
| D10-02 | UAT follows real role-separated workflows on staging | Screenshots/single admin account do not demonstrate operational permissions |
| D10-03 | Promote the Day 09 artifact and reviewed migration | Any fix changes candidate identity and requires relevant tests plus release validation |
| D10-04 | Begin with the small verified pilot group and dataset | Operational learning and reconciliation precede wider rollout |
| D10-05 | Owner approves a concrete candidate/destination/data/users/timing | Existing authorization persists; request only genuinely missing operational decisions |

## Go-live and incident diagrams

```mermaid
flowchart TD
    Candidate[Day 09 candidate and evidence] --> UAT[Named users run acceptance workflows]
    UAT --> Gates{L01 to L11 satisfied?}
    Gates -->|No| Blocked[Staging only; exact blockers and owners]
    Gates -->|Yes| Freeze[Freeze input data and artifact]
    Freeze --> Backup[Maintenance mode and recovery point]
    Backup --> Deploy[Reviewed migration and artifact deployment]
    Deploy --> Data[Load verified pilot data and reconcile]
    Data --> Smoke{L12 production smoke passes?}
    Smoke -->|Yes| Pilot[Enable pilot and hand over support]
    Smoke -->|No| Recover[Keep writes stopped; rollback or recover]
```

```mermaid
sequenceDiagram
    actor User
    participant Owner
    participant Operator
    participant App
    User->>Owner: Report suspected access or stock error
    Owner->>Operator: Start incident response
    Operator->>App: Stop affected writes and preserve evidence
    Operator->>Owner: Impact, checkpoint and recovery options
    Owner->>Operator: Operational recovery decision
    Operator->>App: Tested fix or rollback/recovery
    Operator->>Owner: Reconciliation and verified service state
```

## Release gate contract and example

Use the authoritative [L01–L12 checklist](../release/MVP_ACCEPTANCE_AND_LAUNCH.md). Do not create a different abbreviated approval rule in code. Each gate needs actual evidence tied to the candidate; requirement mapping alone is not evidence.

**Illustrative preflight predicate — proposed testable release-tool helper:**

```csharp
public sealed record GateEvidence(
    string Id, bool Passed, string ArtifactSha256, string EvidencePath);

public static bool PreDeploymentGatesPass(
    IReadOnlyCollection<GateEvidence> gates, string artifactSha256)
{
    if (string.IsNullOrWhiteSpace(artifactSha256)) return false;

    return Enumerable.Range(1, 11).All(number =>
    {
        var matches = gates.Where(g => g.Id == $"L{number:00}").ToArray();
        return matches.Length == 1 && matches[0].Passed
            && matches[0].ArtifactSha256 == artifactSha256
            && !string.IsNullOrWhiteSpace(matches[0].EvidencePath);
    });
}
```

This helper is a structural safeguard only. The release process must verify the actual evidence exists, pertains to the candidate, and includes required human UAT/operational decisions. It cannot infer owner approval from a file path, checkbox or elapsed time. Test missing/duplicate/stale/failed gate cases. No gate records should be fabricated to satisfy it.

**Release record template — actual values required before go-live:**

```text
Candidate commit and artifact hash:
Reviewed migration ID and hash:
Target host/database identifiers (no secrets):
Production configuration version:
Verified import source hashes and expected totals:
Pilot users and business owner:
Recovery checkpoint, rollback path and operator:
L01-L11 evidence and operational decision:
Deployment start/end time (Asia/Dhaka and UTC):
L12 actual smoke/reconciliation results:
Final state: NOT_READY / STAGING_ONLY / PILOT_LIVE / RECOVERY_IN_PROGRESS
```

## Role-separated user acceptance

Use the shared synthetic fixture in staging with real named participants controlling appropriate test roles. Record expected/actual result, participant and defect for each scenario. Avoid combining requester, approver and operator into one session.

| Participant | Scenario | Acceptance result |
|---|---|---|
| Administrator | Create/disable users, change roles, confirm MFA/session revocation | User lifecycle works; no business powers granted implicitly |
| Operator | Register camera/laptop, print and physically scan labels | Correct authenticated identity and usable device flow |
| Employee + department manager | Submit camera request, reject wrong department/self-approval, approve correctly | Frozen approved asset/dates, clear status and no reservation promise |
| Operator + employee | Issue approved asset and attempt duplicate issue | Exactly one custody, correct employee/due/condition |
| Operator + warehouse manager | Damaged return, blocked reissue, inspection and clearance | Physical return/history preserved; service only cleared when eligible |
| Operator + independent reviewer | Receive100 A, transfer30 B, issue5 B, count23 B, approve−2 | A70/B23/total93 and traceable reason/reviewer |
| Employee/manager/auditor | Own/department/global reports and unauthorized URL attempts | Correct totals and row/field scopes |
| Owner + recovery operator | Review demonstrated restore/rollback, support guide and escalation | Recovery objectives and operational responsibilities understood |

Use a separate overdue fixture to verify date/status behavior. Any blocking defect returns the candidate to a fix/test cycle. Update hash/manifest and affected evidence after fixes; do not deploy a newly edited build under the old UAT label.

## Deployment sequence

1. Assemble release packet: manifest, test/security findings, UAT record, data reconciliation, recovery/rollback evidence, configuration/target, owner/support and open nonblocking items with owners/dates.
2. Resolve any outstanding operational sign-off on that concrete packet. Scope/access already authorized in the session need no repeated confirmation. Do not mistake this documentation request for permission to publish a live service.
3. Freeze inputs and restrict the change window. Enter verified maintenance/read-only mode, drain writes/imports, and create/record a recoverable pre-change checkpoint.
4. Apply reviewed migration using deployment identity; deploy the exact artifact with production runtime configuration and persisted keys. Never copy staging users/secrets or synthetic transactions into the real dataset.
5. Load approved pilot master/assets/opening stock using Day 08's authenticated resumable loader. Reconcile source counts, per-bin balances, ledger and custody before opening access.
6. Run production smoke: trusted HTTPS, login/MFA, correct account scopes, permitted QR lookup, report consistency, health/logs and an approved designated transaction. Avoid fake movements against actual stock.
7. If L12 passes, enable the named pilot users and record PILOT_LIVE with time/operator. Monitor the first accepted transactions and complete support handover. If it fails, keep writes stopped and follow the rehearsed rollback/recovery process.

## Security and rollback boundaries

Deployment must not re-enable public registration, debug endpoints, broad DB rights or test secrets. Remove/disable bootstrap access and verify production MFA/session behavior. Confirm backup/health alert routing still targets the actual support owner after environment promotion. Real data must remain in the approved storage/access scope.

Immediate stop conditions: unauthorized access, negative/reconciled stock mismatch, duplicate custody, failed migration/startup, critical smoke failure or inability to establish recovery. Preserve logs, candidate and current database. App rollback is safe only with tested schema compatibility. If database recovery loses later accepted transactions, document/reconcile them with the owner's recovery decision; never silently discard them.

No-go report: gate ID, exact failing test/dependency, business impact, evidence, responsible person, next fix/action and which checks need rerunning. A calendar deadline does not waive a gate.

## Files, acceptance and handoff

Finalize `docs/evidence/uat.md`, `release-manifest.md`, `day-10.md` and `docs/operations/` user/deployment/recovery/support guides. Update [status](../IMPLEMENTATION_STATUS.md) with the actual release state and follow-up work.

- [ ] Named users accept workflows with role separation and real device scan.
- [ ] All pre-deployment gates have candidate-matching evidence; no blocking defects.
- [ ] Actual migration/artifact/configuration match the tested packet.
- [ ] Production import and first approved transactions reconcile; L12 passes.
- [ ] Support owner has operating, backup, alert and recovery access/instructions.
- [ ] Final report says PILOT_LIVE only after the actual rollout; otherwise STAGING_ONLY with blockers.

For the first pilot week, the owner checks failed operations, custody/stock reconciliation, overdue exceptions and backup status each working day. Codex helps investigate and prepare tested fixes when invoked; it is not an assumed unattended monitoring service. Expand users/assets only after the operational review.

> Execute Day10 under docs/planning/DATABASE_DEFERRED_PLAN.md. First demonstrate backup/restore/rollback and finish G09 for the integrated candidate. Then run named UAT, complete G10/L01–L12 and perform only the authorized controlled release. If integration/recovery/UAT fails, extend remediation and keep no-go status.

## UI contract — Final Acceptance

## Status

U01–U18 source packages complete. Release **NO-GO** until the current revision is compiled, tested against SQL, and accepted in the actual browser/device and pilot workflows. Static, mocked and standalone fixture evidence is not release certification.

## Source audit and corrections

| Finding in U17 | U18 correction | Verification |
|---|---|---|
| `_Layout.cshtml` loaded entity-picker CSS and both picker scripts on every workspace route, even without their corresponding controls. | Scope the assets to the controllers with actual Razor consumers; preserve defer, versioning and order. | Static comparison against every view directory. Preview samples set controller route data explicitly. |
| `entity-picker.js` used repeated `matches.includes` scans, rebuilt native option nodes on unchanged queries and rewrote the live status. | Normalize option labels once; Set membership; skip identical option lists and status text. Keep native selection, resets, submit values and the existing lookup limits. | Mock regression and 500-option Chromium fixture. |
| `site.js` linked validation to controls hidden by ancestors or made inert. | Remove unavailable target links; still open closed native details for valid targets, and recheck availability on activation. | Real DOM fixture. |
| Report and label `data-print` buttons appeared functional before their JS was installed. | Hide until handler installed; keep disabled QR state authoritative; add browser Print guidance for no-JS use. | Source checks and mocked browser print API. |
| Obsolete account creation hash/disclosure listeners survived the U14 dedicated editor. | Remove unused listeners; native fragment navigation remains. | Source search found no remaining old disclosure or link. |
| Shell/selection styles could lose distinct focus or active indication under forced-colors settings. | System-color focus and active outlines; selected equipment/tracking controls and semantic status boundaries; internal scroll margins and skip-link wrapping. | Forced-colors and keyboard fixture; manual assistive-technology checks remain open. |

No changes to controllers, business rules, database or dependencies. No speculative CSS consolidation or minification of shared legacy styles: cascade interactions with compiled MVC pages have not been verified. Asset savings are raw referenced bytes, not measured transfer or latency: 13,026 bytes and three resources avoided per cold workspace page with neither picker; actual compression and cache effects vary. Request editor only avoids the old 2,463-byte entity script; selector pages avoid the old 7,476-byte request script (picker itself grows slightly). No latency claim.

## Release gates

Follow [MVP acceptance](../release/MVP_ACCEPTANCE_AND_LAUNCH.md), [Day09 integration handoff](../operations/sql-integration.md) and the current U18 evidence (historical reference excluded). U18 does not close the existing G01–G10 or launch gates. Run actual compilation and acceptance using the [release checklist](../release/REVISION5_UI_ACCEPTANCE.md).
