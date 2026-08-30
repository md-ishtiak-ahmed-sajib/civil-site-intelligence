# Project Requirements Document

Civil Site Intelligence is documented here as it exists in the repository. For
plain-language feature details, see the [product feature guide](features.md).

## 1. Project Overview

Civil Site Intelligence is a U.S.-only application for preliminary civil-site
screening. A user selects a point and a radius from 0.25 to 5 miles. The app
collects observations from authoritative U.S. public sources, keeps the source
evidence, and creates an immutable report that can be reviewed in the browser or
saved as PDF, CSV, GeoJSON, or an offline copy when the user's plan permits it.

The product solves an early-research problem: relevant flood, terrain, soil,
water, environmental, transportation, jurisdiction, weather, and other public
records are spread across different systems. The app brings those records into
one traceable workspace without turning them into an engineering conclusion.

> Civil Site Intelligence is not a survey, engineering design, geotechnical
> investigation, environmental due-diligence opinion, flood determination,
> permit or regulatory decision, code-compliance decision, or professional
> advice. Missing or unavailable data never means that risk is absent.

The current product supports individual accounts. Organization workspaces,
shared projects, and team roles are not implemented.

## 2. Target Users

The application uses one individual-account workflow for every user. The names
below are user personas, not separate authorization roles.

### Civil consultants

Civil consultants use the app to prepare an early desktop review, preserve the
public evidence available on a particular date, and identify questions for site
visits, agencies, surveyors, geotechnical consultants, and environmental
professionals.

Main workflow: create a project, select a site, generate a report, inspect each
source and limitation, export the snapshot, and verify important observations.

### Developers and land buyers

Developers and land buyers use the app to compare preliminary public context
before paying for specialist investigations. The app helps them ask better
questions; it does not clear a property or determine feasibility.

Main workflow: screen a carefully chosen point at a focused radius, widen the
radius for surrounding context, review attention items, and share the sourced
report with qualified advisers.

### Planners and project managers

Planners and project managers use projects and immutable reports to keep a
repeatable record of early site research and the source dates behind it.

Main workflow: organize reports by project, review module and subsource status,
refresh when current data matters, and use exports in project coordination.

### Students and researchers

Students and researchers can use the report and evidence ledger to understand
how public U.S. datasets describe a location. They receive the same preliminary
screening product and limitations as every other user.

## 3. Core Features

Status meanings in this document:

- ✅ **Implemented** — present in the repository. This does not by itself mean
  that every production credential, imported dataset, or deployed integration
  has been validated.
- 🚧 **Partially implemented** — code exists, but production configuration,
  imported data, deployed validation, or external approval is still required.
- 📋 **Planned** — supported by the documented roadmap, not committed delivery.

| Capability | Status | Current behavior |
| --- | --- | --- |
| Projects and site reports | ✅ Implemented | Individual users can create, rename, and delete projects and create reports from an address, WGS84 coordinates, or a map point. |
| U.S.-location validation | ✅ Implemented | Census geography is resolved before job creation; unsupported foreign coordinates are rejected without consuming report quota. |
| Immutable snapshots and refresh | ✅ Implemented | A run preserves its site and source results. Refresh creates a new report snapshot instead of overwriting the old one. |
| Core modules | ✅ Implemented | Flood, Terrain, Soils, Water, Environment, and Transportation adapters and report sections exist. Transportation requires an approved NBI/SNBI import to return production data. |
| Context modules | ✅ Implemented | Jurisdiction and Conditions are Free; Climate, Seismicity, Air Quality, Solar Resource, Wetlands, and Land Cover are Pro. Some require production keys or configured official services. |
| Local Context | ✅ Implemented | Versioned, allowlisted pilot contracts exist for NYC, Chicago, Washington, DC, Texas, California, and Florida, with Data.gov links treated only as discovery. Legal/source approval and current production imports remain release gates. |
| Independent source processing | ✅ Implemented | Providers run with bounded concurrency and isolated failures. Available sections persist as providers finish. |
| Honest source statuses | ✅ Implemented | `available`, `no_data`, `outside_coverage`, `temporarily_unavailable`, `not_entitled`, and `failed` remain distinct. |
| Evidence and attention items | ✅ Implemented | Observations retain provider metadata, dates, coverage, disclaimers, response checksums, and available artifacts. Deterministic rules cover FEMA SFHA, sampled terrain slope, NRCS hydric/group-D soils, ECHO formal actions, FHWA condition fields, NWS alerts, AirNow categories, and NWI intersection. The terrain rule is derived from sampled elevations; none is a risk score. |
| Interactive and static maps | ✅ Implemented | The report supports Azure Maps layers when configured and a coordinate fallback. The server can store a report-specific 800×450 basemap for production PDF and offline use, but capture is best-effort and does not reproduce interactive layers or the radius ring. |
| PDF, CSV, and GeoJSON | ✅ Implemented | PDF is available to both plans; Free PDFs are watermarked. CSV and GeoJSON require Pro. |
| Offline saved reports | ✅ Implemented | Completed or partial reports and required evidence files can be saved in IndexedDB; new reports and live refreshes are unavailable offline. |
| Free and Pro entitlements | ✅ Implemented | Effective access is controlled by an explicit commerce mode. Development uses Local Pro. Private beta can use expiring payment-free grants or one configured owner-only Beta Developer entitlement bound to signed External ID email/object-ID claims. The first Store release is Free-only, and Stripe Checkout/portal/webhooks remain implemented but inactive until a later legally supported release. |
| Owner-unlimited private beta | ✅ Implemented and deployed in beta | A separate fail-closed unlimited flag applies only when the exact signed email and immutable object ID match protected beta configuration. API rate limits, provider limits, Azure usage, other users, production, and Store behavior remain unchanged. |
| Branding | ✅ Implemented | Pro users can add a validated PNG or JPEG company logo for reports. |
| Account export and deletion | ✅ Implemented | Users can export account data and request cloud/local cleanup. Production deletion and Stripe failure/retry scenarios still require deployed verification. |
| Accessibility and themes | 🚧 Partially implemented | Keyboard focus, status text and icons, dark mode, forced colors, and reduced motion are implemented. The required manual screen-reader, high-contrast, keyboard, and 200% zoom release review is not signed off. |
| Azure production deployment | 🚧 Partially implemented | Bicep, containers, migrations, monitoring resources, and deployment runbooks exist; no validated production environment is recorded. |
| Microsoft Store release | 🚧 Partially implemented | PWA packaging configuration and Store runbooks exist. PWABuilder packaging, certification, hidden release, and seven-day soak are incomplete. |
| Workflow enhancements | 📋 Planned | Report comparison, saved layer presets, project notes/checklists, source-change notifications, and configurable PDF covers are documented recommendations, not release commitments. |

[Detailed Feature Documentation](features.md)

## 4. Main User Flows

### Sign in and manage projects

1. The production PWA redirects the user through Microsoft Entra External ID.
2. The API validates the bearer token and scopes all records to the authenticated
   user ID.
3. The user creates, renames, opens, or deletes an individual project.

Development uses an explicit Development-only `demo-user`. This is not an
alternative production sign-in method.

### Create and review a report

1. The user searches an address, enters coordinates, or moves the map point.
2. The user selects 0.25, 0.5, 1, 2, or 5 miles.
3. The API validates coordinates, confirms U.S. eligibility, checks project and
   report allowance, creates a queued immutable snapshot, and dispatches work.
4. Entitled provider adapters run independently. Pro adapters are not called for
   Free users.
5. The UI polls the report while results are persisted and displays completed
   modules without waiting for every provider.
6. The user reviews observations, source dates, coverage, warnings, evidence,
   artifacts, and attention items.

The report is `failed` only when no entitled provider returns usable data. It is
`partial` when usable information exists but one or more providers fail or are
temporarily unavailable.

### Refresh, retry, and export

- Refresh creates a new source snapshot and may consume a run after usable data
  returns.
- A retry reruns one retryable module on the existing report.
- PDF uses the same immutable report observations and evidence metadata. The
  production Playwright path also reuses the stored report basemap when capture
  succeeds; the supported local fallback is a reduced text-only PDF.
- Pro users can download CSV and GeoJSON with available geometry and evidence
  references.

### Save and use an offline report

1. The user saves a completed or partial report while online.
2. The PWA downloads all referenced evidence artifacts and verifies their
   SHA-256 checksums. It also attempts to download the report basemap; an offline
   copy can still use the coordinate fallback when that optional map is absent.
3. IndexedDB stores the snapshot for that browser/device.
4. Offline views are labeled historical. New scans, refreshes, and network
   exports remain disabled until connectivity returns.

### Access, optional billing, and account deletion

- Local Development uses an explicit Local Pro entitlement. The private beta
  can use an expiring `beta_grant` or a configured owner-only
  `beta_developer` entitlement; neither path collects payment. The developer
  entitlement currently uses normal Pro quotas and is revoked by configuration
  mismatch, configuration disablement, account deletion, or retirement of the
  beta. The locally implemented, not-yet-deployed unlimited option allows only
  that exact email/object-ID-bound beta developer to bypass application report
  and project quotas; it does not remove rate limits or external constraints.
- The first Store release uses `disabled` commerce and exposes only Free access.
- In a separately approved future `stripe` release, Checkout creates the Pro
  subscription, the customer portal manages it, and signed webhooks are the
  entitlement source of truth. Cancellation preserves access through the paid
  period except when account deletion requests immediate cancellation.
- Account deletion removes account records and artifacts through retry-safe
  cleanup. It first cancels a subscription only when Stripe commerce is active.
  A Stripe-linked account cannot be deleted while cancellation is inactive;
  this prevents an orphaned charge. The browser clears offline data after
  successful deletion.

## 5. Functional Requirements

1. Accept only eligible U.S. and supported-territory points before queueing or
   quota use.
2. Accept only the five supported radii and preserve the selected WGS84 point in
   the report snapshot.
3. Enforce individual ownership on projects, reports, artifacts, branding,
   exports, offline metadata, billing links, account export, and deletion.
4. Enforce Free/Pro entitlement before calling a Pro provider.
5. Preserve all six module statuses in the API, UI, PDF, exports, telemetry, and
   offline copy.
6. Isolate provider failures and save usable partial results.
7. Consume report quota only after at least one entitled provider returns usable
   data; downloading an existing snapshot must not consume quota.
8. Preserve provider, source, retrieval/effective time, unit, coverage,
   disclaimer, version, and checksum information when available.
9. Keep refresh snapshots immutable and distinguish cached or imported data from
   live results.
10. Restrict clickable source links to allowlisted HTTPS source hosts. Host
    allowlisting is a security control, not proof of legal/source approval.
11. Use the same immutable observation and artifact references in interactive,
    PDF, CSV, GeoJSON, and offline representations.
12. Disable report creation and live refresh when the PWA is offline.
13. Require deliberate approval when a pinned local-source schema changes.
14. Keep provider and billing credentials on the server.
15. Require an explicit deployed commerce mode. Restrict `beta_grants` to the
    beta release channel. Expire invited grants; bind any non-expiring owner
    developer entitlement to the configured exact signed External ID email and
    object ID. Make Stripe endpoints unavailable outside `stripe` mode.
16. Support an explicit beta-only unlimited owner setting without granting the
    exception to another email, object ID, invited grant, commerce mode, or
    release channel. Preserve API/provider rate limits and usage monitoring.
17. Launch the first Microsoft Store submission in `disabled` commerce mode as
    a Free-only product; a paid release requires separate legal and operational
    approval.

## 6. Non-Functional Requirements

### Responsiveness and device support

The UI supports desktop and tablet layouts and changes to a bottom-navigation
layout below 780 px. The PWA targets normal browsers plus Windows 10/11 Store
installation through PWABuilder/MSIX.

### Performance

Provider work is bounded to six concurrent modules and an 85-second processing
budget. The release target is report orchestration below 90 seconds at p95 under
normal provider conditions. This target still requires validation in Azure.

### Security and privacy

Production must fail startup when required authentication, database, storage,
queue, map, PDF, telemetry, or billing configuration is absent. The API uses
Bearer authentication, owner-scoped data access, exact-origin CORS, rate limits,
HSTS/HTTPS, safe error responses, allowlisted source hosts, and telemetry
redaction. Secrets and private signing material must not enter the browser or
repository.

### Accessibility

Status is communicated with text and icons, focus is visible, light/dark and
Windows forced-colors behavior exists, and reduced-motion preferences are
respected. WCAG 2.2 AA is the release target; manual accessibility approval is
still outstanding.

### Reliability and traceability

Report jobs are idempotent, provider failures are isolated, queued work uses a
transactional outbox in production, evidence uses SHA-256 checksums, and cached
or imported results retain provenance. Government availability is never a
readiness dependency for the application itself.

## 7. Integrations

| Integration | Implemented use |
| --- | --- |
| Microsoft Entra External ID | Tenant-configured production sign-in and API bearer tokens; the enabled identity methods depend on external tenant configuration |
| Azure Maps | U.S. address search, reverse geocoding, browser map, feature layers, and static report map |
| Stripe | Implemented optional Pro Checkout, portal, subscription state, and signed webhooks; inactive for private beta and the first Free-only Store release |
| Azure Database for PostgreSQL/PostGIS | Production records, caches, source checks, and imported spatial data |
| Azure Service Bus | Production report dispatch from the transactional outbox |
| Azure Blob Storage | Non-public, owner-scoped evidence, maps, PDFs, exports, and branding artifacts through managed identity, private endpoint, and private DNS |
| Azure Container Apps and Static Web Apps | API/worker/PDF/jobs and hosted PWA deployment target |
| Application Insights/OpenTelemetry | Repository telemetry instrumentation plus Azure monitoring, alert, and workbook resources; deployed end-to-end validation remains incomplete |
| FEMA NFHL | Flood mapping |
| USGS services | Terrain, hydrography/water monitoring, seismicity, and land cover |
| USDA NRCS | Soil mapping and component context |
| U.S. EPA | ECHO environment records and AirNow observations/forecast |
| U.S. Census Bureau | Jurisdiction context and U.S.-eligibility resolution |
| NOAA/NWS | Current conditions, alerts, forecasts, and climate normals |
| U.S. DOE NLR | Reference solar-resource context through PVWatts v8 |
| USFWS NWI | Mapped wetland/deepwater context |
| FHWA and allowlisted state/local publishers | Imported transportation data and pinned Local Context pilot packs; release approval remains external |

## 8. Current Product Status

The implementation-status record documents local and CI verification of the
application foundation. That evidence does not automatically cover later
uncommitted documentation changes. The 15-module product, local development
mode, contracts, tests, containers, infrastructure definitions, and operational
runbooks are substantially implemented. The private Azure beta has protected
AirNow/NLR configuration and approved active FHWA/FDOT imports. It is not
deployed to production or submitted to the Microsoft Store.

The beta owner-unlimited change and post-fix 18-site diagnostic run are
deployed/completed. The run exposed obsolete cached Wetlands results; the
targeted cache revision passed the transferred organization's required checks,
merged, and is deployed. A newly authorized Wetlands snapshot is still needed
for live acceptance. Accessibility, security, failure, restore, deletion,
parity, monitoring, source-contract, and qualified civil/environmental and
legal/privacy review also remain. Production is blocked on separate
authorization, final hosted legal material, Store certification, and the
hidden-release soak. See
[implementation status](../release/implementation-status.md) for the live record.

## Related Documentation

- [Documentation Index](../README.md)
- [Architecture](../engineering/architecture.md)
- [Development Rules](../engineering/development-rules.md)
- [Development Phases](development-phases.md)
- [Design System](../engineering/design-system.md)
- [Implementation Status](../release/implementation-status.md)
- [AI Agent Instructions](../../AGENTS.md)
- [Product Feature Guide](features.md)
