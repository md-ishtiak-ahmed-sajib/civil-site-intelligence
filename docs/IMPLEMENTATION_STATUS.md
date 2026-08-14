# U.S.-only enrichment implementation status

This is the release-gate record for the enrichment plan. `Not-connected-to-project/public-apis-master` was used only as discovery material, is excluded by `.gitignore`, and is not copied, packaged, or treated as an API license.

## Latest local verification — 2026-08-15

- Preserved the 130-file beta foundation in Git commit `4d65be5` on `codex/us-enrichment-release` using the repository-local author identity supplied by the owner.
- Restored the frozen pnpm workspace and .NET solution successfully; frontend/PDF linting, two Vitest tests, the production PWA build, the Release .NET build, and all 24 deterministic .NET tests pass.
- Regenerated the OpenAPI JSON and TypeScript client with no contract drift. Docker Compose configuration validation also passes.
- Both opt-in live tests pass: the Houston report completes with evidence and a valid PDF, and NOAA NCEI returns the current 1991–2020 normals contract.
- Started the local API at `http://localhost:5187` and the production PWA preview at `http://localhost:5173`. Health, manifest, shell, development authentication, and browser rendering checks pass without console errors.
- Confirmed a Toronto report request returns HTTP 422 without changing quota. A Houston smoke report produced a valid partial snapshot with six available Free modules, seven correctly skipped Pro modules, a 13,923-byte PDF, and a working IndexedDB offline-save toggle.
- The local smoke report honestly exposed current external limitations: FEMA was temporarily unavailable during the run, and Transportation cannot be available until an annual FHWA NBI/SNBI dataset is imported.
- Actual Edge installation, true network-disconnected reload, Lighthouse/PWABuilder/MSIX certification, production credentials, Azure deployment, and the seven-day soak remain manual or external release gates. WACK is an optional deprecated local preflight; Partner Center certification is authoritative.

## Implemented in the repository

- Authoritative Census coordinate-geography validation before quota, project creation, or queue dispatch; Azure Maps search is restricted to `countryRegion=US` and filtered again server-side.
- Versioned 15-module registry exposed by OpenAPI, dynamic Core/Context/Local navigation, explicit plan/coverage/freshness/disclaimer metadata, and `not_entitled` rendering with an upgrade action.
- Observation geometry, distance, observed/valid time, source-record ID, context radius, and local subsource status across report JSON, UI, CSV, GeoJSON, PDF text, and IndexedDB snapshots.
- Free providers: Census jurisdiction and NWS alerts/latest observation/24-hour hourly forecast.
- Pro providers: NOAA NCEI 1991–2020 station normals, USGS ten-year M2.5+ catalog within 100 miles, U.S.-filtered AirNow observations/forecast within 25 miles, documented PVWatts v8 reference solar resource, NWI features/status coverage, and versioned NLCD center/sample/impervious context.
- Local framework with four-query concurrency, source isolation, point-only zoning/land-use, radius-based nearby features, source totals, 100-record truncation notices, geometry, evidence, and sensitive ownership/contact-field suppression.
- Pilot connections for NYC, Chicago, DC discovery/resolution, TxDOT roadway/projects, California north/south statewide zoning, California general-plan land use, Caltrans AADT, FDOT AADT/live stations, and Data.gov metadata-only discovery.
- Entitlement enforcement before provider invocation, six-provider bounded orchestration, 85-second report budget, resilient partial reports, EF Core PostgreSQL migrations, provider-result cache records, and source dataset version records.
- Key Vault secret references and user-assigned managed identities for API/worker; Blob and Service Bus roles; optional ACR pull roles; deterministic OpenAPI regeneration and Bicep compilation in CI.

## Remaining before closed beta

These items require additional implementation or source-owner validation and must not be represented as complete:

1. Store clipped NLCD raster evidence in Blob Storage and make selected offline copies retain the corresponding map artifact. The current adapter records versioned WMS sample evidence, not a clipped raster file.
2. Split NWS cache entries so `/points` metadata can live for 24 hours and observations/forecast for 10 minutes while alerts remain at two minutes. The safe module-level cache currently uses the shortest two-minute lifetime.
3. Build the scheduled Florida weekly RCI/AADT import into PostGIS. The current Florida pack queries official AADT and active traffic layers live.
4. Pin DC item IDs/layer URLs/effective years per deployment and persist/alert on schema checksums. The current adapter resolves official records dynamically and isolates missing layers, but does not yet approve a deployment pin set.
5. Add explicit versioned field maps and schema-checksum alerts for every Socrata/ArcGIS pilot source; run source-owner contract probes and commercial-use/attribution review before feature flags are enabled in production.
6. Complete source-version discovery/import scheduling for static NOAA/NLCD artifacts and expand automated golden checks for the verified NCEI Common Access station/data contracts.
7. Add production alert rules/dashboards for provider authentication, rate limits, schema changes, circuit breakers, local dataset rollover, queue backlog, PDF/billing failures, and rejected international records.
8. Run the 12-site golden matrix, Pro-key live contract tests, PDF/map/offline artifact parity, WCAG 2.2 AA manual testing, load/degradation/security testing, and civil/environmental interpretation review.

## External release actions

- Deploy Bicep to a disposable Azure resource group, verify migrations/PostGIS/backups/restore, configure a real NWS contact User-Agent, Key Vault provider keys, Entra External ID, Azure Maps RBAC/token flow, Stripe product/webhooks, DNS/HTTPS, and telemetry alert destinations.
- Import current FHWA NBI/SNBI and approved static datasets with recorded year/checksum.
- Approve and host privacy, terms, support, export/deletion, source attributions, and subscription disclosures.
- Reverify the Partner Center reservation and approved public manifest identity recorded in `info.md`; retain non-public Partner Center identifiers only in the restricted release record.
- Produce final screenshots/icons/certification credentials; run Lighthouse, PWABuilder, optional WACK preflight, MSIX install/upgrade/uninstall, and authoritative Partner Center certification; publish hidden, complete the seven-day soak, then enable discoverability.
