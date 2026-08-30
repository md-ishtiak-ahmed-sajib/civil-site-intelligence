# Project Development Phases

The phases below are a logical reconstruction from the repository tree, Git
history, and current project records. They describe verifiable groups of work;
they are not claimed to be the original project schedule.

## Project Status

The implementation-status record documents local and CI verification of the
release-candidate application foundation; it does not imply that later
uncommitted documentation edits have passed CI. The U.S.-only 15-module report
product, PWA, API, worker,
persistence, exports, offline records, billing foundation, infrastructure code,
and release runbooks are substantially implemented.

The disposable private Azure beta is deployed: shared resources remain in East
US/East US 2, the location-bound application stack runs in Central US, and
owner authentication plus initial report, PDF, offline, and U.S.-rejection
smoke tests passed. The owner has Developer Beta Pro without payment while
Stripe remains disabled. The app is not deployed to production and nothing is
published through the Microsoft Store. The active phase remains production and
release validation. See
[implementation status](../release/implementation-status.md) for the current
operational record.

## Completed Phases

### Phase 1 — Beta foundation

**✅ Complete in the repository**

- Created the pnpm/.NET monorepo, React/Fluent PWA, ASP.NET Core API, shared core,
  background worker, PDF renderer, data tools, tests, and Bicep foundation.
- Added individual projects, site reports, report states, immutable snapshots,
  quotas, partial results, PDF/CSV/GeoJSON, offline copies, branding, account
  export/deletion, and Stripe integration.
- Implemented the six Core provider modules and U.S. location validation.
- Established the preliminary-screening boundary and six explicit provider
  statuses.

### Phase 2 — Build, legal, feature, and Store documentation foundation

**✅ Complete as a documentation foundation**

- Added local build/run guidance, product feature documentation, proprietary
  licensing and notices, privacy and signing policy sources, deployment
  runbooks, and Microsoft Store submission material.
- Recorded the reserved Store identity and Store-only signing path in controlled
  release documents.
- Added source, professional-review, security/privacy, golden-site, and
  implementation-status records.

The documents intentionally remain review-ready rather than final where they
contain production URLs, retention, legal, source, or professional approvals.

### Phase 3 — U.S.-only national and local enrichment

**✅ Complete in the repository**

- Expanded the module catalog to 15 Core, Context, and Local modules.
- Added Census/NWS Free context plus NOAA climate, USGS seismicity, EPA AirNow,
  NLR PVWatts solar, USFWS wetlands, and USGS/MRLC land-cover Pro adapters.
- Added versioned official Local Context packs for NYC, Chicago, Washington,
  DC, Texas, California, and Florida.
- Added local source-contract field allowlists, schema checks, pinned DC layers,
  official Data.gov discovery-only links, and approval-safe source monitoring.
- Added NBI/SNBI and FDOT import tools, provider/raw caching, source versions,
  temporal/geometry fields, NLCD evidence images, and non-public artifacts.
- Preserved U.S.-only filtering and plan-based provider short-circuiting.

### Phase 4 — Repository-side release hardening and supply-chain controls

**✅ Complete in the repository**

- Replaced production schema creation with EF migrations and a dedicated
  migration tool/job while retaining SQLite convenience for Development.
- Added fail-closed production validation for API, worker, authentication,
  queues, storage, maps, providers, billing, PDF, and telemetry.
- Added rate limits, liveness/readiness checks, exact-origin CORS, HTTPS/HSTS,
  forwarded-header controls, safe Problem Details, telemetry redaction, source
  link allowlisting, and logo validation.
- Hardened Stripe subscription price checks, webhook idempotency/order,
  `past_due` grace, recovery, cancellation, and account-deletion handling.
- Added a checksum-verified, best-effort report basemap for the production PDF
  and offline view and excluded Azure Maps assets from service-worker
  precaching. The basemap is not a copy of the interactive source layers.
- Added non-root containers, digest/provenance procedures, Bicep validation,
  CodeQL, dependency/secret/container scanning, SBOMs, and migration tests.

### Phase 5 — Local Pro testing and provider recovery diagnostics

**✅ Complete in the repository**

- Made the Development demo identity Pro by default so all adapters can be
  exercised locally without weakening production entitlement checks.
- Kept Local Pro clearly labeled and restricted demo behavior to Development or
  an explicitly enabled local preview.
- Added provider-readiness information and optional module diagnostics,
  attempted time, and freshness metadata.
- Improved FEMA/terrain source recovery and historical stale-cache fallback
  while retaining honest degraded statuses and provenance.
- Added schema-approval and cache-provenance coverage across report, export,
  PDF, offline, OpenAPI, and TypeScript representations.
- Added explicit commerce modes: payment-free expiring grants for the private
  beta, a billing-disabled Free Store release, and isolated dormant Stripe
  capability. A restricted beta job grants or revokes access without storing
  user identifiers in its logs.
- Added repository support for a non-expiring, owner-only Beta Developer Pro
  entitlement. It uses normal Pro quotas and requires exact signed/configured
  External ID email and immutable object-ID claims in beta `beta_grants` mode.
- The later-approved owner-only unlimited beta exception remained Phase 6 work
  and is now deployed without changing the completed Phase 5 boundary.

## Current Phase

### Phase 6 — Production and release validation

**🚧 In progress / externally blocked**

Repository-controlled implementation is substantially complete and the private
Azure beta application stack is running with owner-only unlimited Developer
Beta Pro. The targeted Wetlands cache revision is deployed. Remaining work
includes its newly authorized live-snapshot verification, broader deployed
evidence, ongoing source-contract review, production inputs, and qualified
reviewers.

Confirmed current work:

- Continue from the deployed Azure trial, budget, ACR, Maps account, generated
  HTTPS origins, External ID, managed identities, private data services, and
  protected beta OIDC deployment. Keep production OIDC absent and do not
  require Stripe for the private beta or first Free-only Store release.
- Validate backups/restore, monitoring and gated log-query alerts, and the
  complete private-network and cross-user security behavior in the deployed
  Central US workload.
- Keep the approved FHWA 2025 and FDOT 2026-08-26 imports active with version
  and checksum provenance. AirNow and NLR beta inputs are deployed. Scheduled
  source changes must continue to fail closed until deliberately approved.
- Retain the deployed owner-only unlimited beta exception. The post-fix 18-site
  run and Toronto rejection are recorded. The Wetlands-only cache revision
  passed the transferred organization's complete CI/security suite and is
  deployed; verify it with a newly authorized Wetlands snapshot.
- Complete manual keyboard, screen-reader, forced-colors, dark-theme, and 200%
  zoom testing; deployed performance/load, provider-failure, cross-user,
  billing, deletion, report/evidence/checksum consistency, static-map delivery,
  and backup/recovery testing.
- Obtain source-contract, privacy/legal, and civil/environmental approvals.
- Complete PWABuilder/Partner Center packaging, certification, hidden/direct-link
  release, and the seven-day production soak.

## Confirmed release work

**⬜ Planned and required before public release**

1. Close every owner input in
   [owner release checklist](../release/owner-release-checklist.md).
2. Record the deployed test evidence and reviewer approvals.
3. Host approved privacy, terms, support, export, and deletion pages on the
   production HTTPS origin.
4. Package and certify the production PWA against the reserved Store product.
5. Meet the hidden-release soak targets before enabling public discoverability.

## Non-committed roadmap

Recommended **Next** and **Later** ideas are maintained only in the
[product feature guide](features.md). They are advisory, are not release tasks
or delivery promises, and remain subject to evidence, legal, privacy, security,
source, and professional review. The product exclusions recorded there remain
out of scope rather than future phases.

## Remaining release work

The source-level presentation and Blob-networking inconsistencies recorded by
the August 22 audit have been corrected. The remaining deployed and external
work is release-critical:

- The Free-tier PWA and digest-pinned API/worker/PDF application stack are
  deployed and an initial authenticated Free-report smoke test passed.
  Production resources/OIDC remain intentionally absent.
- FHWA/FDOT imports, protected AirNow/NLR beta inputs, and owner-only unlimited
  beta access are deployed. Full monitoring-alert validation and production
  configuration are not complete.
- The initial and post-fix 18-site diagnostic runs are recorded. The latter
  exposed obsolete Wetlands cache entries; its targeted fix is deployed but a
  new live snapshot has not yet verified cache bypass. Manual accessibility
  review, deployed load/security/failure tests, and PostgreSQL restore records
  remain incomplete.
- Source contracts and civil/environmental interpretations are not signed off.
- Privacy, terms, retention, international processing, billing/refund, and
  liability material needs qualified review and final hosted URLs.
- The Store package, certification, hidden release, and soak are incomplete.

Azure Maps performance should be measured in the deployed PWA before further
optimization. It is a recorded recommendation, not a confirmed defect.

## Related Documentation

- [Documentation Index](../README.md)
- [Product Requirements](requirements.md)
- [Product Feature Guide](features.md)
- [Architecture](../engineering/architecture.md)
- [Development Rules](../engineering/development-rules.md)
- [Design System](../engineering/design-system.md)
- [Implementation Status](../release/implementation-status.md)
- [AI Agent Instructions](../../AGENTS.md)
