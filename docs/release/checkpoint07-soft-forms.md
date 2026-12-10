# Softer sign-in and shared forms — 10 December 2026

The owner requested correction of the basic boxy input/form design on sign-in and other screens. This refinement changes four CSS files: foundation controls, authentication layout, shared identity styles and account role choices. It follows the [form/table audit](checkpoint07-form-table-audit.md); that report and its candidate identity remain historical evidence for the preceding iteration.

## Implemented presentation

- Replaced full input outlines with a soft filled surface, 12px corners and a contrast-bearing bottom edge. Native select/date/number/search/password/text/textarea controls share the treatment; checkbox/radio behavior is preserved.
- Removed the enclosing sign-in card border/shadow, opened up the white form area and inset the rounded dark brand panel. Mobile keeps a compact brand header and full-width form controls.
- Integrated the existing Show/Hide password button into the field, reserving text space and retaining its accessible name, native button behavior and 44px minimum target. Authentication fields are 52px high; secret autocomplete and constraints are unchanged.
- Replaced boxed section headings and gray action trays with simple dividers and open spacing. Account roles use soft selectable areas without an additional enclosing outline; checked, invalid and keyboard-focus states stay explicit.
- Preserved two-pixel focus outlines, red validation/messages, disabled/read-only differences, reduced-motion rules and full system-color borders in forced colors. No floating-label or placeholder-only field design was introduced.

The authoritative contract is [forms](../design-system/forms.md). No C#, Razor, JavaScript, schema, migration, dependencies or test assertions changed. There is no database mutation in this visual work or its layout checks.

## Verification and evidence

Actual commands/results and exact source/evidence hashes are in the companion [machine record](checkpoint07-soft-forms-verification.json). Raw reports and captures are retained in ignored `artifacts/quality/soft-forms*` and `artifacts/quality/ui-form-table/soft-forms/`. The locked Release validator, existing source/browser suites, real-role operational form audit and focused sign-in/reset checks are recorded separately. Prior SQL integration and six-role posting results are not represented as rerun for this CSS refinement.

| Current check | Actual result |
|---|---|
| Locked Release build | PASS; zero warnings/errors via `scripts/build/validate.ps1 -WithoutSql` |
| Offline .NET tests | 83 Domain + 172 Application + 330 Web = **585 passed**, zero failures/skips; run `1d6f0c7dbf404260a59478f0bb46baf4` |
| Existing source/browser runner | **27 suites / 1,284 assertions passed** via `scripts/quality/verify.py --browser` |
| Public sign-in/reset layouts | **69 checks passed** at 1440/768/390/320px, including focus, labels, reveal, inset spacing, forced colors, reduced motion and no-JavaScript fallback |
| Real-role operational layouts | **94 cases / 464 checks passed**; four authenticated roles, reflow, labels/descriptions, native fields, invalid forms, lookup selection, tables/print and approval/return controls |
| New field surface contrast | Body text **14.37:1**, muted text **5.98:1**, bottom boundary **3.53:1** |
| Live local host | Strict HTTPS login/liveness both 200; process 3004, loopback-only on ports 7243/5243 |

Implementation identity: **`a8f307909e359737af9f60ba1d8a31c0739114a211679b13fd0149f083791f28`**, covering 472 implementation/configuration files. Exact changed-file and raw-evidence hashes are in the machine record. Four CSS files differ from the prior UI candidate; all 17 migration/snapshot sources and all non-CSS implementation are unchanged. Documentation and ignored audit tooling are excluded from the implementation inventory.

An initial rapid public-page screenshot pass reached the application's normal authentication endpoint rate limit. The capture was paced for its rerun; no rate-limit or security setting was changed.

## Visual review

| Screen | Before | Refined |
|---|---|---|
| Sign-in, desktop | [Before](../../artifacts/quality/soft-forms/before/sign-in-1440.png) | [Refined](../../artifacts/quality/soft-forms/after/sign-in-1440.png) |
| Sign-in, phone | [Before](../../artifacts/quality/soft-forms/before/sign-in-390.png) | [Refined](../../artifacts/quality/soft-forms/after/sign-in-390.png) |
| Reset password, phone | [Before](../../artifacts/quality/soft-forms/before/reset-password-390.png) | [Refined](../../artifacts/quality/soft-forms/after/reset-password-390.png) |
| Asset editor, phone | [Prior audit](../../artifacts/quality/ui-form-table/after-final/asset-form-390.png) | [Refined](../../artifacts/quality/ui-form-table/soft-forms/asset-form-390.png) |
| Account editor, desktop | [Prior audit](../../artifacts/quality/ui-form-table/after-final/account-form-1440.png) | [Refined](../../artifacts/quality/ui-form-table/soft-forms/account-form-1440.png) |

Captures contain blank public authentication forms or synthetic inventory/personnel only. No credentials, authenticator enrollment material or session values are captured.

The local app remains at **https://localhost:7243/Account/Login**. Manual screen-reader/device and physical print/QR acceptance remain open; automated checks do not establish complete accessibility or pilot approval. All operational G/L gates remain unchanged.
