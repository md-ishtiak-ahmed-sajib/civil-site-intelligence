# Civil Site Intelligence implementation status

Last repository audit: **2026-08-17**. The application remains a U.S.-only beta foundation and is not yet a public Microsoft Store release. `Not-connected-to-project/public-apis-master` remains excluded discovery material and is not distributed or treated as licensing authority.

Verified working-tree base commit: `ea8e50439e4ee82e0a4f8983150343495bad8a88` (`docs: simplify local and Store guide`). The release-completion changes described below are currently uncommitted and must be reviewed and committed before deployment.

## Implemented in the repository

- React/Fluent PWA, ASP.NET Core API, separate worker, Playwright PDF renderer, SQLite development, PostgreSQL production persistence, Service Bus jobs, Stripe entitlements, exports, offline reports, Bicep, and the versioned 15-module registry.
- U.S.-eligibility resolution before queueing or quota use; Azure Maps U.S.-restricted search; explicit module/subsource statuses and partial reports.
- Core modules: FEMA flood, USGS terrain, NRCS soils, USGS water, EPA ECHO, and imported FHWA bridge support.
- Context modules: Census jurisdiction, NWS conditions, NOAA climate normals, USGS seismicity, U.S.-filtered AirNow, NREL solar resource, NWI wetlands, and Annual NLCD land cover.
- Canonical `us-source-contract-v1` registry for NYC, Chicago, pinned DC, Texas, California, and Florida pilot sources. Every source has an explicit output-field allowlist, geometry mapping, attribution, version metadata, and a persisted reviewed schema checksum. Ownership/contact data is denied again as a second safety check.
- DC item IDs, service layers, and current effective years are pinned; discovery cannot switch a layer automatically.
- Source schema checksums, persistent source-contract checks, weekly monitor, four-request local concurrency, 100-record limit/truncation notices, and `temporarily_unavailable` behavior after an approved schema changes. First-seen schemas are `pending_approval`; neither the monitor nor a scheduled import can approve a replacement automatically.
- Annual NLCD CONUS Collection 1.2/2025 time-enabled WMS, nine screening samples, center impervious context, a 1024×1024 radius-bounded PNG artifact, dataset version, and legacy-year labels for Alaska/Hawaii/Puerto Rico.
- Owner-scoped private evidence-artifact endpoint, SHA-256 references in immutable report JSON, CSV/GeoJSON metadata, PDF HTML embedding, account/project deletion, and Blob/local artifact stores shared by API and worker. API download, PDF rendering, and offline storage verify artifact integrity against the snapshot checksum.
- IndexedDB v2 stores selected report JSON and referenced evidence blobs together; logout, deletion, and offline-copy removal clear both. Offline views are labeled historical.
- NWS raw-response caching: `/points` 24 hours, alerts 2 minutes, hourly forecast/station lookup/latest observation 10 minutes, with original retrieval time retained.
- Idempotent FDOT RCI Top 30 importer with approved fields, schema validation, paged staging, atomic version activation, original fields, PostGIS geography plus original geometry JSON, dataset version/checksum, and a Monday 04:00 UTC Container Apps Job. Initial/changed schemas require the explicit reviewed `--approve-schema` operation; scheduled jobs cannot approve them. Live Florida traffic stations remain separate.
- Application metrics for report/provider/PDF/API outcomes, source-contract monitoring, an Azure Monitor operations workbook, action group, and alert rules for application failures, source contracts, queue backlog/dead letters, PDF, billing, and authentication.
- Balanced beta scaling in Bicep: API and worker warm at one replica, PDF renderer from zero, burstable PostgreSQL with private VNet access and 14-day backups, 30-day logs, private Blob container, managed identities, Key Vault, and worker Blob access. A separate subscription template creates the default USD $100 monthly budget with 50/80/100 percent alerts.
- CI builds all four containers, validates bootstrap/application/budget Bicep, checks contracts, and runs browser/offline/accessibility tests in addition to deterministic tests.

## Verified in the current working tree

- Release .NET solution build: passed with no warnings or errors.
- EF migration/model drift check: passed; imported spatial features use a PostGIS geography column in production.
- Deterministic .NET tests: **29 passed**.
- Frontend/PDF lint: passed.
- Frontend unit tests: **4 passed**, including the user-confirmed service-worker update prompt.
- Production PWA and PDF-renderer build: passed.
- Playwright Chromium release tests: **3 passed** (offline artifact reload/accessibility scan, development sign-in plus Toronto rejection, and partial-report PDF download).
- Live government-provider smoke tests: **2 passed**.
- OpenAPI JSON and generated TypeScript contract: regenerated twice with identical SHA-256 outputs.
- Bicep CLI 0.46.1 compiled `bootstrap.bicep`, `main.bicep`, and `budget.bicep` without Bicep diagnostics.
- Production Dockerfiles for API, worker, PDF renderer, and FDOT importer: all four images built successfully; temporary verification tags were removed afterward.
- Third-party notices regenerated on 2026-08-17; Azure Maps `license.txt`/`thirdpartynotices.txt` and NetTopologySuite/Npgsql spatial notices are included.
- Local Markdown links, ignored discovery catalog, and prohibited identity/secret value scans: passed.

## Repository-controlled work still requiring verification

- Run the 18-site live golden matrix with production provider credentials and imported FHWA/FDOT data.
- Complete manual keyboard, screen-reader, Windows high-contrast, dark-theme, 200% zoom, load, failure-injection, restore, and security reviews.
- Build and push all four Linux container images in CI from the final clean commit and retain the registry digests for release provenance.
- Resolve the Azure Maps production bundle-size warning through a measured performance review; the map library is already route-split but remains a large optional chunk.

## Owner/external release blockers

These cannot be completed from the repository without accounts, credentials, paid infrastructure, or qualified reviewers:

1. Create the Azure subscription/resource groups, install and sign in to Azure CLI, choose the final budget, and deploy a disposable environment.
2. Register the production domain and configure DNS/HTTPS for the PWA/API.
3. Configure production Entra External ID, Azure Maps, Stripe, AirNow, NREL, Key Vault secrets, alert recipient, backups, and restoration procedure.
4. Import the current FHWA NBI/SNBI release and run the first FDOT weekly snapshot.
5. Complete provider commercial-use, redistribution, attribution, and source-owner contract review using [SOURCE_CONTRACTS.md](SOURCE_CONTRACTS.md).
6. Complete the civil/environmental sign-off in [PROFESSIONAL_REVIEW.md](PROFESSIONAL_REVIEW.md).
7. Replace privacy/terms effective-date, retention, domain, jurisdiction, and hosted-URL placeholders; obtain qualified legal review.
8. Host privacy, terms, support, account-export, and deletion pages on the production HTTPS domain.
9. Reverify the Partner Center reservation, create private Free/Pro certification credentials, screenshots, icons, listing, and subscription disclosures.
10. Run Lighthouse, PWABuilder, MSIX install/upgrade/uninstall, Partner Center certification, hidden direct-link release, and the seven-day production soak.

Public discoverability remains prohibited until every external blocker is signed off in the restricted release record.
