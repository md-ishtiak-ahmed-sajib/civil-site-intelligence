# Civil Site Intelligence implementation status

Last repository audit: **August 24, 2026**. The application remains a U.S.-only release candidate foundation. It is not deployed for production and is not yet a public Microsoft Store release. `Not-connected-to-project/public-apis-master` remains excluded discovery material; it is neither distributed nor treated as licensing authority.

## Implemented in the repository

- React/Fluent PWA, ASP.NET Core API, separate worker, Playwright PDF renderer, SQLite development, PostgreSQL/PostGIS production persistence, Service Bus jobs, non-public owner-scoped artifacts, exports, offline reports, Bicep, and the versioned 15-module registry.
- U.S.-eligibility resolution before queueing or quota use; Azure Maps U.S.-restricted search; six explicit module statuses; partial reports; immutable snapshots; Free/Pro quotas; and source-specific attention flags.
- Core providers for FEMA, USDA NRCS, USGS terrain/water, EPA ECHO, and imported FHWA NBI/SNBI; national context providers for Census, NWS, NOAA climate, USGS seismicity, U.S.-filtered AirNow, NREL, NWI, and Annual NLCD.
- Versioned local-source contracts for NYC, Chicago, pinned Washington, DC, Texas, California, and Florida. Safe-field allowlists, schema checksums, source-year checks, approval states, four-request concurrency, and 100-record truncation prevent silent source replacement.
- Annual NLCD CONUS Collection 1.2/2025 observations and radius-bounded PNG evidence, with honest legacy/outside-coverage behavior elsewhere.
- NWS cache separation: location metadata 24 hours, alerts 2 minutes, and forecast/station/observation requests 10 minutes while preserving the original upstream retrieval time.
- Weekly FDOT RCI/AADT staging and atomic activation; containerized FHWA import from a non-public Blob object; both require deliberate first-schema approval and preserve source version/checksum/original fields.
- Owner-scoped evidence and static-report-map downloads. When Azure Maps capture succeeds, the same checksum-verified 800×450 report basemap is reused by the production PDF and selected offline copy. It is not a reproduction of the interactive radius or source layers.
- IndexedDB evidence storage and cleanup for offline-copy removal, logout, and successful account deletion. Offline reports are explicitly historical and do not load the interactive Azure Maps SDK.
- Production fail-closed validation for release channel, commerce mode, authentication, PostgreSQL, Service Bus, Blob, Maps, renderer, telemetry, applicable provider configuration, HTTPS origin, and trusted proxy network. Stripe settings are required only in `stripe` mode, AirNow/NREL only when Pro modules can run, and production rejects `beta_grants`. Production API/worker replicas do not migrate automatically.
- Dedicated non-root migration, NBI, FDOT, API, worker, PDF, and restricted release-operations container images. EF migrations now record PostGIS, hardened billing, entitlement source, and access expiry; CI tests empty and prior-version PostGIS upgrades.
- The private PDF renderer uses a digest-pinned Debian 13/Node base and a SHA-256-pinned current Chrome Headless Shell. Runtime npm/Corepack tooling is removed, the browser's complete bundled license remains in the image, and CI separately gates fixable High/Critical findings while retaining the full scan inventory.
- Forwarded-header trust, HSTS/HTTPS redirection, exact-origin CORS/CSP, generic correlated production errors, telemetry redaction, HTTPS/allowlisted-host source-link validation, upload pixel limits, partitioned rate limits, and liveness/readiness checks.
- Stripe SDK signature verification, exact Pro-price validation, transactional/idempotent webhook processing, out-of-order-event handling, seven-day `past_due` grace, recovery/cancellation behavior, and retry-safe subscription cancellation before account deletion.
- Explicit commerce isolation: Development-only Local Pro, expiring payment-free
  beta grants, a billing-disabled Free release, and optional dormant Stripe
  capability. Stripe endpoints return unavailable outside `stripe` mode;
  `beta_grants` is restricted to the beta release channel. A manual beta-only
  job grants/revokes access and logs only a one-way subject reference.
- Route-loaded Azure Maps. The roughly 1.69 MB SDK is excluded from the service-worker precache; non-map and offline report views do not request it.
- Development-only `demo-user` Pro testing invokes all Pro modules without
  weakening deployed commerce enforcement. The authenticated source-readiness
  view distinguishes missing keys, imports, schema approvals, plan gates, and
  recent network degradation without exposing secrets.
- Terrain preserves a valid center elevation when optional surrounding samples time out, limits perimeter sampling to three concurrent requests, and omits slope when sampling is insufficient. FEMA zone and panel calls degrade independently, Polly timeouts are retryable source outages, and official Flood/Terrain results support clearly labeled stale-cache fallback.
- The local source-contract tool lists observed schemas and requires the operator to repeat the exact checksum before approval; approved contracts are never silently replaced.
- The single [owner release checklist](owner-release-checklist.md) records every production input, deployed validation, human approval, and Store gate without placing secrets or private reviewer records in Git.
- Bicep for private-network PostgreSQL and Blob Storage, dedicated Blob private endpoint/private DNS, disabled public Storage networking, managed identities, Key Vault references, Service Bus, probes, monitoring/alerts, recovery windows, custom domains, budget alerts, and separately run migration/import jobs.
- Unauthenticated `/privacy`, `/terms`, `/support`, and `/account-data` routes compile directly from the canonical legal/support Markdown. Draft and placeholder text still blocks production publication until qualified review is complete.
- CI/security workflows for deterministic and browser tests, production PWA validation, EF/OpenAPI drift, PostGIS upgrades, dependency/secret/CodeQL checks, seven non-root container builds, SBOMs, vulnerability scans, and provenance. A protected OIDC release workflow compiles Bicep, runs `what-if`, can deploy the application, and obtains the Static Web Apps upload token only during the job. Deployment images are represented by digest-pinned parameters.

## Verified locally and in Azure preflight on August 24, 2026

- Release .NET solution build: passed with no warnings or errors.
- EF pending-model check: passed.
- Disposable PostGIS: empty database migration, repeat migration, and upgrade from the prior migration passed with PostGIS enabled.
- Deterministic .NET tests: **49 passed**.
- Live-provider smoke tests: **2 passed**; partial upstream availability remains an expected valid outcome.
- Frontend/PDF lint: passed. Frontend unit tests: **5 passed**.
- Local and fail-closed production PWA builds: passed.
- The External ID production build used the beta SPA authority, GUID issuer
  host, exact redirect URI, delegated scope, and demo authentication disabled.
- The previous local desktop Lighthouse preflight recorded **100 performance, 100 accessibility, and 100 best practices**. The current release bundle and production HTTPS deployment must be measured again.
- Playwright Chromium release tests: **4 passed**, including public legal/support access, checksum-verified offline evidence/static map, Toronto rejection, partial report, and PDF download.
- OpenAPI JSON and TypeScript generation: deterministic and current.
- JavaScript production audit and .NET transitive vulnerability audit: no known vulnerabilities reported by the configured registries.
- Azure CLI and Bicep are installed; all three Bicep templates compile locally without diagnostics. The Azure trial subscription is signed in and active, required resource providers are registered, `rg-csi-beta-eus2` exists, and the USD $100 beta budget with 50%, 80%, and 100% alerts is deployed. The portal showed USD $199.78 credit remaining with a September 21, 2026 expiry; pay-as-you-go remains disabled.
- Pull request #2 passed all 13 CI/security checks and was merged to `main`. Its infrastructure change makes `publicWebOrigin` optional and derives exact-origin CORS from the generated Static Web Apps hostname when omitted.
- A Basic beta ACR exists with admin login disabled. All six images were built from the merged `main` commit, pushed with that commit tag, and recorded by SHA-256 digest in the ignored restricted release record.
- A Gen2/G2 beta Azure Maps account exists in East US, the closest approved region after Azure rejected East US 2 for `Microsoft.Maps/accounts`. Local/shared-key authentication is disabled. Its API managed-identity role assignment remains pending until the application identities are deployed.
- The Free-tier beta Static Web App is available at `https://happy-field-07fb5640f.7.azurestaticapps.net` and returns HTTPS 200. It still serves the Azure placeholder; no production PWA build has been deployed.
- All seven production/operations container images built locally and declare
  non-root runtime users. The new release-operations image has not yet been
  pushed to the beta ACR; existing registry digests predate this branch.
- The hardened PDF image generated a valid Letter PDF as the non-root runtime user with browser network requests disabled.
- Third-party notices were regenerated for shipped production projects,
  including release operations, and retain the Azure Maps license and bundled notices.
- Local secret scan, ignored-catalog check, signing-file scan, and prohibited private Store-identifier scan passed.
- A United States External ID beta tenant now exists. Separate single-tenant
  API and SPA registrations were created without credentials. The API exposes
  only delegated `access_as_user`; the SPA has the exact beta redirect URI,
  pre-authorization, and tenant-wide consent.
- `CSI_Beta_SignUpSignIn` exists for the SPA only and uses email/password while
  collecting email and display name. Email OTP is enabled for all users.
  Security Defaults is disabled in the beta tenant and the enabled
  `CSI Beta - Require MFA` Conditional Access policy applies to all users of
  only Civil Site Intelligence Web and requires multifactor authentication.
  The first owner-controlled password/MFA interaction returned an authorization
  result to the exact registered beta `/app` redirect without a visible OAuth
  error. The placeholder returned 404 because the PWA/MSAL callback is not
  deployed; token-claim and deployed API authorization tests remain open.
- Protected GitHub `beta` and `production` environments exist and accept only
  `main`. The beta environment has passwordless Azure OIDC access restricted to
  `rg-csi-beta-eus2` plus the non-secret External ID configuration; the
  production environment intentionally has no Azure credential or variables.
- Partner Center contains an incomplete private, U.S.-only, Free-only draft for
  the owner's Microsoft account. Pricing, audience, category, English listing
  copy, generated IARC ratings, Free-only certification instructions, and the
  manual publishing hold are saved. No package, screenshots, certification
  credential, certification submission, or publication action exists.
- Pull request #4 contains the beta External ID authority, trusted-issuer, and
  delegated-scope enforcement changes. Its application, migration, browser,
  container, dependency, secret-scan, and CodeQL checks passed on August 24,
  2026. The pull request remains open and unmerged pending human review.

## Repository-controlled validation still required

These items need a deployed release-candidate environment or human review and therefore cannot be truthfully marked complete by local automated tests:

1. Run and retain the full 18-site golden matrix with production provider credentials and current FHWA/FDOT imports.
2. Complete manual keyboard, screen-reader, Windows high-contrast, dark-theme, and 200% zoom review.
3. Run Azure load, failure-injection, cross-user access, backup restore, Blob recovery, deletion-retry, immutable report/evidence/checksum consistency, static-map delivery, and Lighthouse tests. Required targets remain report p95 below 90 seconds and desktop Lighthouse performance at least 90.
4. Retain successful CI, security, and container checks for the final reviewed commit, including image digests, SBOMs, scan results, and release provenance; rerun them after every release-affecting change.
5. Complete deliberate source-contract approval and the signed civil/environmental interpretation review.

## Confirmed Azure preflight limitation

The Azure trial rejects ACR Tasks with `TasksOperationsNotAllowed`. This did not
block the beta registry: the exact merged commit was built with local Docker and
pushed through authenticated ACR access. Continue using that fallback unless
Azure enables Tasks; do not upgrade billing solely to obtain remote builds.

## Repository release corrections

The Projects hero now reports 15 modules, the browser favicon uses the product
mark, both themes define all referenced CSS variables, the attention-rule label
includes derived deterministic rules honestly, and Blob public networking is
disabled behind a dedicated private endpoint. These changes passed the latest
GitHub CI/security suite on pull request #1 and were merged to `main`. They still
require a disposable Azure application deployment before they are treated as
production-validated.

## Owner and external release blockers

The [owner release checklist](owner-release-checklist.md) is the single
authoritative handoff and evidence index. It covers:

- production ownership and configuration: Azure-generated HTTPS origins, Entra, Maps,
  commerce mode, provider credentials, monitoring, GitHub OIDC, and data imports;
- source, [professional](../quality/professional-review.md), privacy, legal, and
  hosted-page approvals; and
- Partner Center verification, private certification identities, listing
  assets, PWABuilder packaging, hidden release, and the seven-day soak.

Use the [deployment runbook](../operations/deployment.md), [source-contract
register](../operations/source-contracts.md), [privacy policy](../legal/privacy-policy.md),
[terms draft](../legal/terms-of-use-draft.md), and [Store release guide](microsoft-store-release.md)
for detailed procedures. Do not copy those checklists back into this status file.

Public discoverability remains prohibited until every deployed, professional, legal, provider, security, billing, and Store gate is recorded as approved in the restricted release record.
