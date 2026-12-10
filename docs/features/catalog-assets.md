# Catalog, assets, locations and QR

Current presentation refinement (10 December 2026): asset sections use clear native legends, compact labeled lookup filters and grouped actions; mobile guidance follows the editable fields. Register tables keep identifiers/status words intact and gain desktop header context. Asset identity, validation, permissions and QR payload/print geometry are unchanged. See [current form/table contract](../design-system/forms.md) and [audit evidence](../release/checkpoint07-form-table-audit.md).

Current subject reference assembled from the original business and UI specifications. Requirements and acceptance conditions remain binding; old implementation examples, file targets, dates and completion statements are historical design context, not instructions to repeat work or proof of current behavior. Use [current status](../IMPLEMENTATION_STATUS.md) and [release gates](../release/required-release-gates.md) for execution. Original sources and exact section dispositions are in the [traceability register](../release/checkpoint04-document-map.json) and companion archive.

## Original requirement context (historical status, not current evidence)

**Implementation status: B02 BUILD-READY; G02 SQL/device acceptance deferred.** See actual execution evidence (archived: `docs/archive/revision6/evidence/day-02.md`) and [synthetic preview guide](../operations/preview.md). Requirements: FR-07–13, FR-15; NFR-01–03, NFR-09–10. Security: S04–06, S08, S10–11. Target accepted outcome: camera/laptop registration, persistent history and authenticated physical QR lookup.

## Entry conditions and boundaries

B01 offline foundation must be build-ready; G01 SQL acceptance is deferred to Day09. Reuse actor resolution, policies, audit, clock and shared context. Create master data and asset identity today; no checkout or direct stock editing. Plan hosting/canonical HTTPS configuration and use synthetic fixtures now; connect/deploy the SQL-backed staging slice on Day09. Photos/uploads and kit hierarchies are deferred.

## Design decisions

| ID | Decision and rationale | Consequence |
|---|---|---|
| D02-01 | CatalogItem describes a type; Asset represents one physical serialized item | Quantity items never create Asset rows; reusable cables must be classified deliberately |
| D02-02 | Immutable normalized code/tag identity; optional serial number is not globally unique | Preserve tag history; corrections to identity need a deliberate audited policy rather than arbitrary edits |
| D02-03 | Fixed tracking type/unit after the first reference | No reinterpretation of stock or historical requests; create a new item for a different tracking model |
| D02-04 | QR contains canonical HTTPS asset URL; scanning only resolves identity | No encoded permission, employee information or write action; private network/DNS must work on phones |
| D02-05 | Deactivation preserves history and blocks new use | No cascade deletes; active custody/stock checks mature as later modules arrive |
| D02-06 | Actual boundaries are ICatalogService/ICatalogStore | Shared application rules for SQL adapters and separate synthetic tooling |
| D02-07 | Code/AssetTag store canonical normalized identity directly | Unique indexes need no competing Normalized* columns |
| D02-08 | Guard order is category, item, warehouse, location; sorted IDs within each | Day03 extracts/reuses this parent-lock convention |
| D02-09 | Separate non-shipping preview host with isolated synthetic data/auth | No production bypass; fake counters/gates are not SQL evidence |
| D02-10 | U02 editor loads nullable `ItemRow.TrackingLocked` using the existing reference query; lists leave it unloaded | Display guidance only; domain rules remain authoritative and Day03 extends references for stock |
| D02-11 | U02 master forms use unique field IDs, explicit false checkbox values and server-resolved immutable edit identity | Reliable deactivation/validation; submitted code/warehouse cannot redefine an existing record |

## Entity and lookup diagrams

```mermaid
erDiagram
    Category ||--o{ CatalogItem : groups
    CatalogItem ||--o{ Asset : serialized_instances
    Warehouse ||--o{ StorageLocation : contains
    StorageLocation ||--o{ Asset : last_storage_location
    CatalogItem {
        guid Id PK
        string NormalizedCode UK
        string TrackingType
        string UnitCode
        boolean IsActive
    }
    Asset {
        guid Id PK
        string NormalizedAssetTag UK
        string ServiceStatus
        string Condition
        bytes RowVersion
    }
```

```mermaid
sequenceDiagram
    actor Operator
    participant Phone
    participant Web
    participant App
    participant SQL
    Operator->>Phone: Scan printed QR
    Phone->>Web: GET canonical asset URL
    Web->>Web: Authenticate and validate local return URL
    Web->>App: Resolve permitted asset projection
    App->>SQL: Scoped identity/status query
    App-->>Web: Basic or privileged fields
    Web-->>Phone: Asset detail with allowed actions only
    Note over Web,SQL: GET does not issue or return an asset
```

## Schema, commands and views

Create Category, CatalogItem, Warehouse, StorageLocation and Asset in `CatalogAssetsLocations`. Include unique normalized codes/tags, bounded fields, required FKs and rowversion on editable records. Keep Asset service status separate from future custody; initial InService means eligible only when later custody/fault conditions are also satisfied. Asset location means last storage location.

Commands: CreateCatalogItem, EditCatalogItem, CreateLocation, RegisterAsset, EditAssetDetails, DeactivateAsset. Routes: `/catalog`, `/locations`, `/assets`, `/assets/{id}`, `/assets/{id}/label`. Warehouse Manager/Operator edit; employees see basic identity/availability without custodian, private history or purchase details. Auditor gets authorized read projections. Separate projections are safer than serializing the entire entity and hiding columns in HTML.

**EF mapping fragment — Infrastructure, not Domain:**

```csharp
builder.Property(x => x.NormalizedAssetTag)
    .HasMaxLength(64).IsRequired();
builder.HasIndex(x => x.NormalizedAssetTag).IsUnique();
builder.Property(x => x.RowVersion).IsRowVersion();
builder.HasOne(x => x.CatalogItem).WithMany()
    .HasForeignKey(x => x.CatalogItemId)
    .OnDelete(DeleteBehavior.Restrict);
```

**Input contract sketch:**

```csharp
public sealed record RegisterAssetCommand(
    Guid CatalogItemId,
    string AssetTag,
    string? SerialNumber,
    string Make,
    string Model,
    Guid StorageLocationId,
    string Condition);

public sealed record EditAssetDetailsCommand(
    Guid AssetId,
    string Make,
    string Model,
    string? SerialNumber,
    byte[] ExpectedRowVersion);
```

Service status, active flag, tags and custody are not arbitrary editable detail fields. Use dedicated authorized transitions. Form rowversion is a concurrency precondition, not authority; validate its encoding and reject missing tokens.

**Update algorithm — pseudocode:**

```text
authorize current actor for Assets.Edit
load permitted asset
validate bounded editable fields
compare/set EF original RowVersion to submitted ExpectedRowVersion
apply only whitelisted detail changes
stage redacted audit
save in transaction; on concurrency exception roll back and show refresh conflict
```

The source item/location must be active at registration, protected against concurrent deactivation through commit. Introduce one shared master-row locking/revalidation convention now; later operational writers must participate. Reject location deactivation while it holds active stored assets; add stock checks on Day 03 and custody checks on Day 06. Do not ship a placeholder that always permits deactivation.

## Security and validation design

Normalize using trim and a specified invariant case convention; enforce database uniqueness in addition to friendly prechecks. Reject unknown tracking type/unit and inactive references. No raw HTML for names/notes; use Razor encoding and parameterized queries. Allowlist sort/filter fields; page at 25/max100.

Build QR from a configured canonical base URI validated at startup, not the request Host header. The QR library runs locally and is pinned/reviewed. Generate/print only after record authorization. Login redirect is local-only. Scanned IDs never bypass scope checks. Require HTTPS and test the actual phone/network route.

Keep audit of edits/deactivation and return safe 409 conflicts instead of database stack traces. Purchase details are optional in the requirement; omit them from the minimal schema/UI if unused rather than collecting unnecessary financial information.

## File targets and ordered work

| Target | Work |
|---|---|
| `Domain/Catalog/` and `Domain/Assets/` under Domain project | TrackingType, service state, entities and validation rules |
| `Application/Catalog/`, `Application/Assets/` | Commands, projections, scope and deactivation checks |
| `Infrastructure/Persistence/Configurations/` | Keys/FKs/rowversion/indexes and migration |
| `Web/Controllers/AssetsController.cs`, catalog/location controllers | Thin scoped view/form endpoints |
| `Web/Views/Assets/` | Register/edit/detail/print label, manual tag lookup |
| Integration/Web test projects | Uniqueness, stale edit, scope and registration tests |

Paths above are relative to the corresponding `src/NIAWMS.*` project.

1. Implement domain types/mappings/migration and constraints; prove duplicate normalized tags fail in SQL.
2. Implement application commands plus audit and deactivation invariants.
3. Build complete forms/lists/detail/error states, including archived history.
4. Add QR generation/print and manual tag entry; retain authenticated return URL flow.
5. Run tests, deploy to selected staging route, scan camera and laptop labels on the intended device.

## Acceptance checks

- [ ] `CAM-001`, ` cam-001 ` and case variants cannot create separate assets.
- [ ] A quantity catalog item cannot register an Asset; changing referenced tracking type/unit fails.
- [ ] Two edits with the same original rowversion produce one conflict; no silent overwrite.
- [ ] Anonymous/unauthorized QR lookup leaks no sensitive data; employee projection excludes custodian/history.
- [ ] Deactivation preserves history and cannot race registration into an invalid location/item.
- [ ] QR scan reaches correct authenticated detail; manual tag lookup works; scanning never mutates data.
- [ ] Named user can register/search/print both sample assets through UI; keyboard/error states are usable.

Run relevant Domain, Integration and Web tests plus existing identity checks. Record physical scan outcome separately from automated label generation; one does not prove the other.

## UI contract — Assets

26 November 2026. Cumulative source implementation on U05.

- All six Assets views updated: directory, create, edit, detail, find and label. Retain server filtering/paging, list return context and native HTML tables. Separate first-use/no active records, filtered empty and out-of-range page recovery.
- Registration keeps one native POST; explicitly marks required fields, links validation and shows missing setup prerequisites. The success receipt is set after a successful service call and scoped to the matching asset and management access. Repeat registration uses only item and location as optional GET defaults, rechecked against active lookups. Tag, make, model, serial and condition are not copied (condition returns to existing Good default). Final authorization and eligibility remain in application services.
- Detail separates service state, physical custody, issue eligibility and last storage location. Preserve existing data visibility and maintenance/custody link restrictions. No reservation guarantee. History and QR label stay accessible from record context. Record sections are native anchor links, not fake tabs.
- Edit conflicts show latest saved and attempted descriptive fields, retaining the stale version and blocking submission until a deliberate reload. No automatic merge. User must copy desired changes before reload. Archive keeps its POST, required reason and version; rule/validation failures return the detail view with HTTP 400/409, explicit failure, and refreshed record for review. Forbidden/not found remain distinct. No automatic retry.
- Tag lookup stays read-only, with linked field errors and keyboard-scanner support. QR label uses the existing authenticated local image endpoint and canonical URL. JS disables the print button until the image loads; failed image offers reload. Browser print is still available, and actual print hardware must be checked. Camera scanning deferred to U10 and large searchable selectors to U08.
- Scoped assets.css and assets.js only loaded by Assets layout. No new dependencies, migrations or seeds; Application, Domain, Infrastructure unchanged.

## Acceptance
Run U01–U06 static checks and `dotnet test NIAWMS.sln`. Exercise registration receipt and repeat defaults; verify duplicate tag, no setup, stale concurrent edit and archive rejection; employee vs manager vs auditor data boundaries; QR failure, image scanning and print at target dimensions; mobile widths 320/390/768 and desktop. Verify against real SQL and physical devices before acceptance.

Next: U07 — Catalog, categories, locations and warehouse setup.

## UI contract — Catalog Setup

26 November 2026. Cumulative source implementation on U06; runtime acceptance pending.

## Implemented experience

- Catalog directory exposes all definitions, serialized equipment and quantity supplies as real server-side filter links. Search text and include-inactive settings are preserved, page resets to 1. Existing native table, count, filters and pagination remain. Distinguish out-of-range, filtered-empty and no-active-definition states. Units show code plus human-readable meaning.
- Create/edit uses native labeled radio cards for tracking type. JavaScript constrains serialized units to EA, selecting EA on an explicit tracking-type switch; Quantity allows the existing supported units. Invalid returned values are not silently changed on page load. Without JavaScript the native form still submits and the server validates combinations. Referenced items still show fixed tracking and unit; identity code stays fixed. Missing active categories are flagged with a setup link.
- Setup navigation displays loaded and active counts, with a sequence of categories, pilot warehouse and storage locations. Separate local search and active-state filtering for each loaded section; clear returns focus to search. Open editors stay visible even outside the filter. Closed forms remain in the DOM, not reset. Existing server-rendered expandable editors remain usable without JavaScript. These filters do not search beyond the existing 500-record lookup limit.
- No second pilot warehouse creation offered; location creation requires an active warehouse. Failed new forms remain visible for recovery. Existing immutable codes, parent warehouse, reference-based deactivation restrictions and authorization stay enforced by the application services.
- Catalog and master conflict views compare latest saved fields with the attempted draft, preserve submitted version and require an explicit reload. No automatic overwrite. The Web controllers refresh current scoped data for the comparison on conflicts; the original draft is retained. Catalog success messages are shown only following a completed server save.
- All four affected Razor views updated, semantic styles in catalog.css and a scoped progressive enhancement in catalog-setup.js. No new production dependencies or schema changes. Large searchable entity selectors remain U08.

## Acceptance

Run `node scripts/ui/catalog-setup.test.cjs` and the U01–U06 scripts; run `dotnet test NIAWMS.sln` in the project environment. Verify create/edit for both tracking types, invalid combinations, locked tracking, missing prerequisites, scoped read-only access, stale edits, duplicate codes, referenced deactivation blocks, filters preserving open drafts, keyboard navigation and 320/390/768/1440px widths. Confirm real SQL behavior before acceptance. No runtime screenshots supplied for U07.

Next: U08 — Searchable entity selectors and equipment request draft preservation.
