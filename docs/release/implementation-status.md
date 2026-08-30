# Civil Site Intelligence implementation status

Last repository audit: **August 30, 2026**. The application remains a U.S.-only release candidate foundation. It is not deployed for production and is not yet a public Microsoft Store release. `Not-connected-to-project/public-apis-master` remains excluded discovery material; it is neither distributed nor treated as licensing authority.

## Implemented in the repository

- React/Fluent PWA, ASP.NET Core API, separate worker, Playwright PDF renderer, SQLite development, PostgreSQL/PostGIS production persistence, Service Bus jobs, non-public owner-scoped artifacts, exports, offline reports, Bicep, and the versioned 15-module registry.
- U.S.-eligibility resolution before queueing or quota use; Azure Maps U.S.-restricted search; six explicit module statuses; partial reports; immutable snapshots; Free/Pro quotas; and source-specific attention flags.
- Core providers for FEMA, USDA NRCS, USGS terrain/water, EPA ECHO, and imported FHWA NBI/SNBI; national context providers for Census, NWS, NOAA climate, USGS seismicity, U.S.-filtered AirNow, NLR PVWatts, NWI, and Annual NLCD.
- The solar adapter and source metadata use the current NLR Developer Network
  host. The existing `Nrel*` option and secret names remain backward compatible
  after the former NREL developer domain was retired in May 2026.
- Versioned local-source contracts for NYC, Chicago, pinned Washington, DC, Texas, California, and Florida. Safe-field allowlists, schema checksums, source-year checks, approval states, four-request concurrency, and 100-record truncation prevent silent source replacement.
- Annual NLCD CONUS Collection 1.2/2025 observations and radius-bounded PNG evidence, with honest legacy/outside-coverage behavior elsewhere.
- NWS cache separation: location metadata 24 hours, alerts 2 minutes, and forecast/station/observation requests 10 minutes while preserving the original upstream retrieval time.
- Weekly FDOT RCI/AADT staging and atomic activation; containerized FHWA import from a non-public Blob object; both require deliberate first-schema approval and preserve source version/checksum/original fields.
- Owner-scoped evidence and static-report-map downloads. When Azure Maps capture succeeds, the same checksum-verified 800×450 report basemap is reused by the production PDF and selected offline copy. It is not a reproduction of the interactive radius or source layers.
- IndexedDB evidence storage and cleanup for offline-copy removal, logout, and successful account deletion. Offline reports are explicitly historical and do not load the interactive Azure Maps SDK.
- Production fail-closed validation for release channel, commerce mode, authentication, PostgreSQL, Service Bus, Blob, Maps, renderer, telemetry, applicable provider configuration, HTTPS origin, and trusted proxy network. Stripe settings are required only in `stripe` mode, AirNow/NLR only when Pro modules can run, and production rejects `beta_grants`. Production API/worker replicas do not migrate automatically.
- Dedicated non-root migration, NBI, FDOT, API, worker, PDF, and restricted release-operations container images. EF migrations now record PostGIS, hardened billing, entitlement source, and access expiry; CI tests empty and prior-version PostGIS upgrades.
- The private PDF renderer uses a digest-pinned Debian 13/Node base and a SHA-256-pinned current Chrome Headless Shell. Runtime npm/Corepack tooling is removed, the browser's complete bundled license remains in the image, and CI separately gates fixable High/Critical findings while retaining the full scan inventory.
- Forwarded-header trust, HSTS/HTTPS redirection, exact-origin CORS/CSP, generic correlated production errors, telemetry redaction, HTTPS/allowlisted-host source-link validation, upload pixel limits, partitioned rate limits, and liveness/readiness checks.
- Stripe SDK signature verification, exact Pro-price validation, transactional/idempotent webhook processing, out-of-order-event handling, seven-day `past_due` grace, recovery/cancellation behavior, and retry-safe subscription cancellation before account deletion.
- Explicit commerce isolation: Development-only Local Pro, expiring payment-free
  beta grants, an optional owner-only Beta Developer Pro entitlement, a
  billing-disabled Free release, and dormant Stripe capability. The developer
  entitlement is provisioned idempotently only from matching signed External ID
  email/object-ID claims, uses normal Pro quotas unless the separate protected
  owner-unlimited flag is enabled, and is ignored outside beta `beta_grants`.
  Stripe endpoints return unavailable outside `stripe` mode. A
  manual beta-only job grants/revokes invited access and logs only a one-way
  subject reference.
- A separate fail-closed owner-unlimited beta option is deployed.
  `BetaDeveloperAccess__Unlimited` is effective only for the configured
  `beta_developer` in beta `beta_grants`; invited grants, other identities,
  production, `disabled`, and `stripe` retain normal limits. `UsageSummary`
  exposes backward-compatible unlimited report/project indicators so the PWA
  does not display false numeric limits.
- Restricted release operations can generate a database recovery manifest from
  aggregate counts/version checksums and run a private Blob version-recovery
  canary. Neither command creates a public endpoint or emits user identifiers.
  The Azure database baseline manifest and Blob version-recovery canary passed;
  a full PostgreSQL backup restore remains open.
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
- CI/security workflows for deterministic and browser tests, production PWA validation, EF/OpenAPI drift, PostGIS upgrades, dependency/secret/CodeQL checks, seven non-root container builds, SBOMs, vulnerability scans, and provenance. Workflow dependencies use immutable SHA pins for their official Node 24 releases. A protected OIDC release workflow compiles Bicep, runs `what-if`, can deploy the application, and obtains the Static Web Apps upload token only during the job. Deployment images are represented by digest-pinned parameters.

## Verified locally and in the Azure beta through August 29, 2026

- Release .NET solution build: passed with no warnings or errors.
- EF pending-model check: passed.
- Disposable PostGIS: empty database migration, repeat migration, and upgrade from the prior migration passed with PostGIS enabled.
- Deterministic .NET tests: **67 passed locally and in CI on the merged cache
  revision**, including owner-only developer
  entitlement claim/mode/quota isolation and non-sensitive recovery-manifest
  checks.
- Live-provider smoke tests: **2 passed**; partial upstream availability remains an expected valid outcome.
- Frontend/PDF lint: passed. Frontend unit tests: **6 passed**.
- Local and fail-closed production PWA builds: passed.
- The External ID production build used the beta SPA authority, GUID issuer
  host, exact redirect URI, delegated scope, and demo authentication disabled.
- The previous local desktop Lighthouse preflight recorded **100 performance, 100 accessibility, and 100 best practices**. The current release bundle and production HTTPS deployment must be measured again.
- Playwright Chromium release tests: **9 passed**, including public legal/support
  access, checksum-verified offline evidence/static map, Toronto rejection,
  partial report/PDF, responsive accessible navigation, historical-entitlement
  derived retry, map failure/fallback/retry, forced colors/reduced motion, and
  Developer Beta wording.
- OpenAPI JSON and TypeScript generation: deterministic and current.
- JavaScript production audit and .NET transitive vulnerability audit: no known vulnerabilities reported by the configured registries.
- A live PVWatts v8 probe against the current NLR host returned versioned
  Houston station metadata plus the expected monthly and annual resource fields.
- Azure CLI and Bicep are installed; all three Bicep templates compile locally without diagnostics. The Azure trial subscription is signed in and active, required resource providers are registered, `rg-csi-beta-eus2` exists, and the USD $100 beta budget with 50%, 80%, and 100% alerts is deployed. The portal showed USD $199.78 credit remaining with a September 21, 2026 expiry; pay-as-you-go remains disabled.
- Pull request #2 passed all 13 CI/security checks and was merged to `main`. Its infrastructure change makes `publicWebOrigin` optional and derives exact-origin CORS from the generated Static Web Apps hostname when omitted.
- A Basic beta ACR exists with admin login disabled. All seven images were built
  from reviewed merged `main` commits, pushed, represented by SHA-256 digest,
  and recorded in the ignored restricted release record.
- A Gen2/G2 beta Azure Maps account exists in East US, the closest approved
  region after Azure rejected East US 2 for `Microsoft.Maps/accounts`.
  Local/shared-key authentication is disabled and the deployed API identity has
  Azure Maps Data Reader access.
- The Free-tier beta PWA is deployed at
  `https://happy-field-07fb5640f.7.azurestaticapps.net`. `/app`, `/privacy`,
  `/terms`, `/support`, and `/account-data` load the application rather than the
  Azure placeholder.
- All seven production/operations container images declare non-root runtime
  users and are present in the beta ACR. The deployed API and worker revisions
  use immutable digests from the latest reviewed `main` commit.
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
  Owner password/MFA sign-in now returns to the deployed `/app`, MSAL completes
  the callback, and authenticated project/account API requests succeed. The API
  rejects anonymous, invalid-audience/issuer, and deployed demo-user requests.
- Protected GitHub `beta` and `production` environments exist and accept only
  `main`. The beta environment has passwordless Azure OIDC access restricted to
  `rg-csi-beta-eus2` plus the non-secret External ID configuration; the
  production environment intentionally has no Azure credential or variables.
- The private repository is owned by the `Sajib-Civil-Engineer-BD`
  organization. The transfer preserved both environments, restored Actions
  execution through the organization's Enterprise-trial allowance, and the
  beta federated credential was updated to the transferred repository's
  immutable organization/environment subject without adding a client secret.
- Partner Center contains an incomplete private, U.S.-only, Free-only draft for
  the owner's Microsoft account. Pricing, audience, category, English listing
  copy, generated IARC ratings, Free-only certification instructions, and the
  manual publishing hold are saved. No package, screenshots, certification
  credential, certification submission, or publication action exists.
- Pull requests #4 through #10 were reviewed and merged after their latest
  commits passed the required application, migration, browser, container,
  dependency, secret-scan, and CodeQL checks.
- The beta shared resources remain in East US/East US 2. With explicit owner
  approval, only the six failed-attempt location-bound resources were removed
  and the VNet, PostgreSQL, private Blob endpoint/DNS links, Container Apps
  environment, API, worker, PDF renderer, and jobs were deployed in Central US.
  All other resources were preserved.
- The migration job completed successfully. The final API and worker revisions
  are healthy, `/health/live` and `/health/ready` return HTTP 200, and the
  Service Bus active and dead-letter counts are zero.
- The initial pre-import owner sign-in produced one Houston report. Seven Free
  modules were available; Transportation honestly reported that its annual FHWA
  dataset was not loaded at that time; Pro modules were `not_entitled`; the
  resulting immutable partial report remained usable.
  Static-map/offline saving and PDF generation returned HTTP 200. Toronto was
  rejected without quota use, leaving usage at one of two reports.
- Live telemetry found and drove fixes for JWT scope mapping, a missing worker
  ASP.NET runtime, lazy enumeration after `JsonDocument` disposal, and EF
  context sharing during parallel provider execution. After the final rollout,
  telemetry contained no disposed-document or concurrent-context exception;
  upstream source-monitor timeouts remained isolated.
- Owner-only Beta Developer Pro is deployed in the private beta with a new
  nullable entitlement object-ID field and EF migration, fail-closed API/worker
  validation, protected Bicep/GitHub workflow inputs, and Account-page labeling.
  Local policy/provisioning tests pass, including wrong email/object ID/scope,
  release-channel/mode isolation, normal Pro behavior for other identities, and
  calendar-month reset. The live owner account now receives the separate
  unlimited application report/project allowance; API/provider rate limits and
  Azure usage monitoring remain.
  Protected AirNow/NLR references are configured and the live beta uses
  `beta_grants`; Stripe remains disabled. This entitlement is not part of the
  planned Free-only Store production configuration.
- The current FDOT roadway contract was deliberately reviewed and approved in
  Azure. Version `2026-08-26` activated 102,422 records; approval arguments were
  removed from the scheduled Monday job after the import.
- The official FHWA 2025 file was downloaded and checksum-verified. The initial
  Azure approval import staged it through managed identity, deliberately
  approved schema checksum
  `5717bb34ca635c4ba2c14a32e678e17399fd4b80abddf84b301399d3131c0001`, and
  restored the persistent job without schema-approval authority. The corrected
  reimport and active record count are recorded below.
- The reviewed live-beta remediation is deployed from digest-pinned `main`
  images. The CSP allowlists Azure Maps apex and wildcard origins; Edge renders
  the Houston road basemap, marker context, controls, and attribution. Explicit
  loading/failure/retry states, immutable derived module retries, operation
  errors, grouped responsive navigation, snapshot lineage, and historical Pro
  wording are live. Accessible navigation names and the grouped selector were
  verified at 1120 and 780 px.
- Live Edge checks also verified keyboard focus, dark-theme switching and
  restoration, no compact-layout horizontal overflow at a 960-pixel CSS
  viewport, and no application-origin console warnings/errors. The reviewed
  “Private beta access” spacing correction and nine-scenario Playwright/axe
  suite are merged and deployed. The subsequent beta workflow completed both
  infrastructure and web jobs successfully; API health/readiness and hosted
  application/legal routes returned HTTP 200 after rollout.
- The authorized 18-site beta matrix created exactly 18 reports: nine complete
  and nine partial. Every entitled national Pro provider was invoked, confirming
  that owner-only Developer Beta Pro remained active. The run record and module
  totals are retained in the [golden-site matrix](../quality/golden-site-matrix.md).
- The matrix exposed two false-`no_data` defects and a provider-isolation gap.
  FHWA packed longitudes used an incorrect factor during import; NWI requested
  obsolete unqualified fields and accepted an ArcGIS error document as zero
  features; Local Context allowed some subsource exceptions to escape. Local
  fixes and regression tests pass.
- The remediation and importer-timeout pull requests passed all required CI and
  security checks and were merged to `main`. Digest-pinned API, worker, and NBI
  images were deployed to the private beta. The corrected atomic FHWA import
  activated 623,173 usable 2025 bridges and skipped 1,020 rows without required
  identity/coordinates. A quota-free immutable retry derived a new Houston
  snapshot and returned 10 nearby bridges; the historical source snapshot was
  not modified.
- A second quota-free immutable Houston retry verified the deployed NWI recovery.
  Wetlands returned `available` with nine mapped feature records and checksum-
  backed USFWS evidence. The simultaneous NWI count response reported eight,
  exposing a live-response race rather than a missing-feature result. The
  reviewed reconciliation fix passed all 14 CI/security checks and is deployed
  in digest-pinned API and worker revision `0000006`; it never reports fewer
  features than the immutable snapshot stores and records the discrepancy as a
  warning. The pre-fix derived snapshot remains unchanged by design.
- The authorized post-fix 18-site run created exactly 18 additional reports:
  nine complete and nine partial. Transportation returned `available` at 13
  sites and honest `no_data` at five. All nine partial results were caused by
  isolated unavailable pilot Local Context contracts; none became a hard report
  failure. The signed-in owner retained unlimited Developer Beta Pro. Toronto
  returned 422 before queueing and did not change report usage. Service Bus
  returned to zero active and zero dead-letter messages.
- The same run showed that every Wetlands result reused a 30-day cache entry
  created before the NWI parser correction. The deployed adapter is correct,
  but result-cache keys did not express adapter revisions. PR #25 added a
  Wetlands-only cache schema revision, passed all 14 application, migration,
  browser, container, dependency, secret-scan, and CodeQL checks after the
  organization transfer, and merged to `main`. Digest-pinned API and worker
  revision `0000008` is deployed. A newly authorized live snapshot is still
  required to close deployed acceptance.

## Repository-controlled validation still required

These items need further deployed evidence or human review and therefore cannot
be truthfully marked complete by the initial beta smoke test:

1. Review every pending local-source contract deliberately. The configured
   TxDOT roadway and project services currently return `Service ... not
   started`; do not switch to a replacement automatically.
2. Complete manual keyboard, screen-reader, Windows high-contrast, dark-theme, and 200% zoom review.
3. Run Azure load, failure-injection, cross-user access, PostgreSQL backup
   restore, deletion-retry, immutable report/evidence/checksum consistency,
   static-map delivery, and Lighthouse tests. The restricted Blob recovery
   canary already passed. Required targets remain report p95 below 90 seconds
   and desktop Lighthouse performance at least 90.
4. Retain successful CI, security, and container checks for the final reviewed commit, including image digests, SBOMs, scan results, and release provenance; rerun them after every release-affecting change.
5. Complete deliberate source-contract approval and the signed civil/environmental interpretation review.

Current deployed data limitations discovered by the matrix:

- The corrected FHWA 2025 rows are active and Houston Transportation is
  verified. Existing matrix snapshots retain their earlier `no_data` values by
  design because report snapshots are immutable.
- The qualified/generalized NWI query, ArcGIS error-document detection, and
  count/feature reconciliation are deployed and targeted Houston verification
  succeeded. Wetlands cache schema revision 2 is now deployed so new executions
  do not select revision-1 entries; a newly authorized snapshot must still
  verify this behavior in Azure. Existing snapshots remain historical evidence.
- NYC, Chicago, DC, Texas, California, and Florida Local Context results still
  require deliberate source-contract review. Dead or changed endpoints remain
  unavailable instead of being silently replaced.

## Confirmed Azure preflight limitation

The Azure trial rejects ACR Tasks with `TasksOperationsNotAllowed`. This did not
block the beta registry: the exact merged commit was built with local Docker and
pushed through authenticated ACR access. Continue using that fallback unless
Azure enables Tasks; do not upgrade billing solely to obtain remote builds.

GitHub Actions execution resumed after the private repository moved to the
`Sajib-Civil-Engineer-BD` organization linked to its Enterprise trial. Required
green checks remain mandatory; do not enable paid usage automatically when that
trial or its allowance ends.

## Repository release corrections

The Projects hero now reports 15 modules, the browser favicon uses the product
mark, both themes define all referenced CSS variables, the attention-rule label
includes derived deterministic rules honestly, and Blob public networking is
disabled behind a dedicated private endpoint. These changes passed the latest
GitHub CI/security suite and were merged to `main`. They are exercised in the
disposable Azure beta but are not production-validated.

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
