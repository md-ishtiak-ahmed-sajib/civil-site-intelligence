# Civil Site Intelligence implementation status

Last repository audit: **August 22, 2026**. The application remains a U.S.-only release candidate foundation. It is not deployed for production and is not yet a public Microsoft Store release. `Not-connected-to-project/public-apis-master` remains excluded discovery material; it is neither distributed nor treated as licensing authority.

## Implemented in the repository

- React/Fluent PWA, ASP.NET Core API, separate worker, Playwright PDF renderer, SQLite development, PostgreSQL/PostGIS production persistence, Service Bus jobs, private artifacts, exports, offline reports, Bicep, and the versioned 15-module registry.
- U.S.-eligibility resolution before queueing or quota use; Azure Maps U.S.-restricted search; six explicit module statuses; partial reports; immutable snapshots; Free/Pro quotas; and source-specific attention flags.
- Core providers for FEMA, USDA NRCS, USGS terrain/water, EPA ECHO, and imported FHWA NBI/SNBI; national context providers for Census, NWS, NOAA climate, USGS seismicity, U.S.-filtered AirNow, NREL, NWI, and Annual NLCD.
- Versioned local-source contracts for NYC, Chicago, pinned Washington, DC, Texas, California, and Florida. Safe-field allowlists, schema checksums, source-year checks, approval states, four-request concurrency, and 100-record truncation prevent silent source replacement.
- Annual NLCD CONUS Collection 1.2/2025 observations and radius-bounded PNG evidence, with honest legacy/outside-coverage behavior elsewhere.
- NWS cache separation: location metadata 24 hours, alerts 2 minutes, and forecast/station/observation requests 10 minutes while preserving the original upstream retrieval time.
- Weekly FDOT RCI/AADT staging and atomic activation; containerized FHWA import from private Blob Storage; both require deliberate first-schema approval and preserve source version/checksum/original fields.
- Owner-scoped evidence and static-report-map downloads. The same checksum-verified 800×450 static map is reused by the snapshot, PDF, and selected offline copy.
- IndexedDB evidence storage and cleanup for offline-copy removal, logout, and successful account deletion. Offline reports are explicitly historical and do not load the interactive Azure Maps SDK.
- Production fail-closed validation for authentication, PostgreSQL, Service Bus, Blob, Maps, renderer, telemetry, provider configuration, Stripe, HTTPS origin, and trusted proxy network. Production API/worker replicas do not migrate automatically.
- Dedicated non-root migration, NBI, FDOT, API, worker, and PDF container images. EF migrations now record PostGIS and hardened billing fields; CI tests empty and prior-version PostGIS upgrades.
- The private PDF renderer uses a digest-pinned Debian 13/Node base and a SHA-256-pinned current Chrome Headless Shell. Runtime npm/Corepack tooling is removed, the browser's complete bundled license remains in the image, and CI separately gates fixable High/Critical findings while retaining the full scan inventory.
- Forwarded-header trust, HSTS/HTTPS redirection, exact-origin CORS/CSP, generic correlated production errors, telemetry redaction, HTTPS/approved-host source-link validation, upload pixel limits, partitioned rate limits, and liveness/readiness checks.
- Stripe SDK signature verification, exact Pro-price validation, transactional/idempotent webhook processing, out-of-order-event handling, seven-day `past_due` grace, recovery/cancellation behavior, and retry-safe subscription cancellation before account deletion.
- Route-loaded Azure Maps. The roughly 1.69 MB SDK is excluded from the service-worker precache; non-map and offline report views do not request it.
- Development-only `demo-user` Pro testing now invokes all Pro modules without weakening production Stripe enforcement. The authenticated source-readiness view distinguishes missing keys, imports, schema approvals, plan gates, and recent network degradation without exposing secrets.
- Terrain preserves a valid center elevation when optional surrounding samples time out, limits perimeter sampling to three concurrent requests, and omits slope when sampling is insufficient. FEMA zone and panel calls degrade independently, Polly timeouts are retryable source outages, and official Flood/Terrain results support clearly labeled stale-cache fallback.
- The local source-contract tool lists observed schemas and requires the operator to repeat the exact checksum before approval; approved contracts are never silently replaced.
- The single [owner release checklist](OWNER_RELEASE_CHECKLIST.md) records every production input, deployed validation, human approval, and Store gate without placing secrets or private reviewer records in Git.
- Bicep for private PostgreSQL/Blob access, managed identities, Key Vault references, Service Bus, probes, monitoring/alerts, recovery windows, custom domains, budget alerts, and separately run migration/import jobs.
- CI/security workflows for deterministic and browser tests, production PWA validation, EF/OpenAPI drift, PostGIS upgrades, dependency/secret/CodeQL checks, six non-root container builds, SBOMs, vulnerability scans, and provenance. Deployment images are represented by digest-pinned parameters.

## Verified locally on August 22, 2026

- Release .NET solution build: passed with no warnings or errors.
- EF pending-model check: passed.
- Disposable PostGIS: empty database migration, repeat migration, and upgrade from the prior migration passed with PostGIS enabled.
- Deterministic .NET tests: **45 passed**.
- Live-provider smoke tests: **2 passed**; partial upstream availability remains an expected valid outcome.
- Frontend/PDF lint: passed. Frontend unit tests: **5 passed**.
- Local and fail-closed production PWA builds: passed.
- Local desktop Lighthouse preflight: **100 performance, 100 accessibility, and 100 best practices**. Production HTTPS must be measured separately.
- Playwright Chromium release tests: **3 passed**, including checksum-verified offline evidence/static map, Toronto rejection, partial report, and PDF download.
- OpenAPI JSON and TypeScript generation: deterministic and current.
- JavaScript production audit and .NET transitive vulnerability audit: no known vulnerabilities reported by the configured registries.
- Azure CLI 2.89.1 and Bicep 0.46.1 are installed; all three Bicep templates compile locally without diagnostics. Azure sign-in and subscription deployment have not occurred.
- All six production container images built locally and run as non-root users; temporary verification images were removed.
- The hardened PDF image generated a valid Letter PDF as the non-root runtime user with browser network requests disabled.
- Third-party notices were regenerated for shipped production projects and retain the Azure Maps license and bundled notices.
- Local secret scan, ignored-catalog check, signing-file scan, and prohibited private Store-identifier scan passed.

## Repository-controlled validation still required

These items need a deployed release-candidate environment or human review and therefore cannot be truthfully marked complete by local automated tests:

1. Run and retain the full 18-site golden matrix with production provider credentials and current FHWA/FDOT imports.
2. Complete manual keyboard, screen-reader, Windows high-contrast, dark-theme, and 200% zoom review.
3. Run Azure load, failure-injection, cross-user access, backup restore, Blob recovery, deletion-retry, PDF/map/export parity, and Lighthouse tests. Required targets remain report p95 below 90 seconds and desktop Lighthouse performance at least 90.
4. Retain successful CI, security, and container checks for the final reviewed commit, including image digests, SBOMs, scan results, and release provenance; rerun them after every release-affecting change.
5. Complete deliberate source-contract approval and the signed civil/environmental interpretation review.

## Owner and external release blockers

These require the publisher's accounts, domain, credentials, paid infrastructure, private certification records, or qualified reviewers:

Use [OWNER_RELEASE_CHECKLIST.md](OWNER_RELEASE_CHECKLIST.md) as the authoritative owner handoff and evidence index. Detailed procedures remain in the linked deployment, source-contract, professional-review, privacy, terms, and Store runbooks.

1. Sign in to Azure, create the subscription/resource groups, choose the final budget, deploy a disposable environment, and validate resource-provider availability, RBAC, private networking, probes, alerts, backups, and restore.
2. Register the production domain; configure `app.<domain>` and `api.<domain>` DNS and HTTPS.
3. Configure production Entra External ID, Azure Maps, Stripe, AirNow, NREL, Key Vault secrets, monitoring recipients, and protected GitHub OIDC environments.
4. Import the current approved FHWA NBI/SNBI file and first FDOT snapshot before enabling their schedules.
5. Complete commercial-use, redistribution, attribution, and disclaimer approval for every enabled source using [SOURCE_CONTRACTS.md](SOURCE_CONTRACTS.md).
6. Obtain civil/environmental sign-off using [PROFESSIONAL_REVIEW.md](PROFESSIONAL_REVIEW.md).
7. Approve the provisional retention schedule; finish refund, tax, governing-law, processing-location, effective-date, and hosted-URL terms; then obtain qualified legal/privacy review.
8. Host privacy, terms, support, account-export, and deletion pages on the production HTTPS origin.
9. Verify the Partner Center reservation and whether the publisher account must be a company account for `Sajib-Civil-Engineer-BD`; prepare private Free/Pro certification identities and final listing assets.
10. Run PWABuilder and Lighthouse against production, create/test the Store package, complete Partner Center certification, publish by hidden/direct link, and pass the seven-day production soak.

Public discoverability remains prohibited until every deployed, professional, legal, provider, security, billing, and Store gate is recorded as approved in the restricted release record.
