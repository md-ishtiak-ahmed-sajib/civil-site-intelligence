# Current Project Memory

This is the concise handoff for the next development session. Source code and
[implementation status](implementation-status.md) remain authoritative when a
statement here becomes stale.

## Completed Since Last Update

- Created and reviewed exactly 18 authorized beta reports for the documented
  golden sites. Nine completed and nine were partial. All entitled national Pro
  modules ran, confirming that owner-only Developer Beta Pro remains active.
- Traced the all-site Transportation `no_data` result to the FHWA importer's
  packed-longitude parser. Both FHWA latitude and longitude fields use the same
  `1,000,000` degree factor; the old longitude factor placed bridges near
  8–17 degrees west.
- Traced the all-site Wetlands `no_data` result to obsolete unqualified NWI
  fields and missing ArcGIS error-document detection.
- Implemented, reviewed, and deployed FHWA parsing, qualified/generalized NWI
  queries, ArcGIS error detection, and Local Context per-subsource failure
  isolation.
- Corrected the persistent FHWA import timeout for the beta database, rebuilt
  the importer from merged `main`, and activated 623,173 usable 2025 bridge
  records with 1,020 rows skipped for missing required identity/coordinates.
  The import retained the approved schema and completed atomically.
- Verified the correction with a quota-free immutable Transportation retry on
  the historical Houston report. The derived snapshot has a different report
  ID and returns 10 nearby 2025 FHWA bridge records; the original snapshot is
  unchanged.
- Verified the deployed NWI recovery with a quota-free immutable Wetlands retry.
  Derived Houston snapshot `f0c6b9e0` reports Wetlands as `available`, preserves
  nine mapped feature records plus authoritative evidence checksum
  `097b2ef2f27643b8cedc15eb3e027948ad9906c0b36eb9a72f9e9ce8752e5c28`,
  and leaves both ancestor snapshots unchanged.
- The live NWI count request reported eight records while the parallel feature
  request returned nine. A reviewed regression fix now prevents this source
  race from undercounting stored feature details, records an explicit warning,
  and is deployed in digest-pinned API/worker revision `0000006`. API live and
  readiness checks remain healthy, and owner-only Developer Beta Pro remains
  enabled.

- Activated the reviewed private-beta `beta_grants` configuration. The owner is
  provisioned as **Developer Beta Pro** from matching signed External ID claims,
  while Stripe remains disabled. AirNow and NLR credentials are present only as
  protected beta secrets/Key Vault references.
- Diagnosed the live blank map as a Content Security Policy error: Azure Maps
  requests its root `atlas.microsoft.com` host as well as subdomains. The
  remediation branch now allowlists both, adds a 12-second failure fallback and
  retry control, and removes the duplicate Static Web Apps configuration.
- Implemented derived immutable module retries. A retry creates a new report ID,
  preserves the original snapshot, checksum-verifies copied artifacts, remains
  quota-free/idempotent, and records its source report and retry reason.
- Added actionable operation notices, contextual historical-entitlement wording,
  grouped responsive report navigation, retained compact-navigation accessible
  names, snapshot lineage, corrected beta wording, and non-mutating provider
  sorting.
- Reviewed and activated the current FDOT RCI contract in Azure. The import
  completed with 102,422 roadway records for version `2026-08-26`; the scheduled
  job was restored without schema-approval authority.
- Downloaded and checksum-verified the official FHWA 2025 national bridge file.
  A full local approval import exposed and corrected the old nationally-unique
  bridge-key assumption; the state/submitter/federal composite imported 624,170
  records and skipped 23 rows without usable required coordinates/identity.
- Merged and deployed the reviewed live-beta remediation from `main` using
  digest-pinned images. The live CSP now permits the Azure Maps apex host and
  subdomains, the interactive Houston basemap renders in Edge, and the map
  fallback, immutable retry, operation-error, historical-entitlement,
  responsive-navigation, snapshot-lineage, and beta-wording fixes are live.
- Ran the Azure migration job, staged the official FHWA file through managed
  identity, deliberately approved schema checksum
  `5717bb34ca635c4ba2c14a32e678e17399fd4b80abddf84b301399d3131c0001`, and
  activated 624,170 bridges with 23 skipped rows. The persistent NBI job was
  then restored without schema-approval authority.
- Verified the deployed PWA and API after rollout: public/legal routes and API
  liveness/readiness return HTTP 200, Developer Beta Pro is active, the old
  Houston report explains historical Pro omissions, the map renders road tiles
  and attribution, and navigation retains accessible names at 1120 and 780 px.
- Expanded Playwright/axe coverage to nine passing scenarios. The suite now
  asserts map-token failure fallback/retry, forced-colors plus reduced-motion
  behavior, compact navigation, offline evidence, immutable derived retry, and
  Developer Beta wording. The reviewed spacing fix keeps “Private beta access”
  readable in the deployed Account bundle.
- Merged the final validation change to `main` and completed beta deployment
  workflow run `33058831271`. Its infrastructure what-if/deployment and PWA
  build/deployment jobs passed. API liveness/readiness and all five hosted
  application/legal routes returned HTTP 200 after rollout.
- Updated pinned workflow dependencies to the official Node 24 action releases:
  `actions/checkout` 7.0.1, `actions/setup-node` 7.0.0, `azure/login` 3.0.2,
  and `pnpm/action-setup` 6.0.10. Pins remain immutable commit SHAs.

- Implemented owner-only Beta Developer Pro in the repository. The API
  provisions it idempotently only when signed External ID email, immutable
  object ID, issuer, audience, and `access_as_user` scope match protected beta
  configuration. The entitlement uses normal Pro quotas and is ignored in
  production, `disabled`, and `stripe` modes.
- Added nullable entitlement object-ID persistence and an EF migration,
  fail-closed API/worker validation, protected Bicep/workflow inputs, Account
  page labeling, and policy/provisioning/migration tests. The exact owner email
  and immutable External ID object ID are now present only as protected beta
  environment secrets.
- Updated the solar adapter and source metadata from the retired
  `developer.nrel.gov` host to the official `developer.nlr.gov` PVWatts v8
  service while retaining the existing `Nrel*` configuration names for
  backward compatibility. A live public `DEMO_KEY` probe returned the expected
  12-month Houston resource series.
- Merged the External ID authority/scope changes after all CI and security
  checks passed, deployed the PWA, and verified owner password/email-code MFA
  sign-in against the live beta API.
- With explicit approval, removed only six failed-attempt location-bound Azure
  resources and recreated the workload network, PostgreSQL, private Blob
  endpoint, Container Apps environment, and workloads in Central US. Shared
  ACR, Maps, Static Web Apps, identity, monitoring, Key Vault, Service Bus, and
  other resources were preserved.
- Ran the database migration job successfully and deployed digest-pinned API,
  worker, PDF, migration, import, and release-operations images. The beta now
  uses owner-only `beta_grants`; Stripe remains disabled.
- Corrected deployed JWT scope handling, changed the worker runtime to include
  the ASP.NET shared framework, fixed source-contract JSON lifetime handling,
  and isolated Transportation provider EF work from the report repository
  context. Each fix passed all required pull-request checks before merge.
- Verified API liveness/readiness, exact-origin CORS, invalid-token rejection,
  disabled demo authentication, an authenticated Houston report, static map,
  offline save, PDF generation, and Toronto rejection without quota use.

## Current Status

The private Azure beta remains deployed and usable at
`https://happy-field-07fb5640f.7.azurestaticapps.net`. Shared resources remain
in East US/East US 2 and the location-bound workload is healthy in Central US.
The owner can sign in, the API and worker are running, PostgreSQL/PostGIS,
Service Bus, private Blob access, PDF rendering, telemetry, and migration jobs
are provisioned, and all 18 authorized golden-site reports were processed.

This is a disposable private beta, not production. Owner-only Developer Beta Pro
is live with normal Pro quotas and no payment collection. The matrix confirmed
that entitled Pro providers run for the owner. Older reports retain their
historical statuses because snapshots are immutable. Corrected FHWA 2025 and
FDOT version `2026-08-26` are active in Azure. A targeted Houston retry verifies
that Transportation now uses the corrected bridge coordinates, and a second
derived retry verifies that NWI Wetlands returns live mapped evidence. The
interactive map CSP fix and responsive remediation are live. Partner Center contains an
incomplete private draft; nothing has been submitted or published.

The Azure portal showed USD $199.78 trial credit remaining, expiring September
21, 2026. Pay-as-you-go is not enabled and must not be enabled during beta
without explicit financial approval.

## Current Work

- Deliberately review pending local-source contracts. TxDOT's two configured
  official services currently report that they are not started; no replacement
  may be accepted automatically.
- Run the remaining accessibility, load, provider-failure, cross-user, restore,
  deletion, and checksum-parity validation against the deployed image digests.
- Validate and enable log-query alerts only after their KQL tables/queries are
  confirmed. Complete source, civil/environmental, privacy, and legal review.
- Finish Partner Center URLs, screenshots, package, protected certification
  credential, certification, private release, and seven-day soak only after a
  separate production approval.

## Next Task

Complete the remaining manual keyboard, screen-reader, Windows high-contrast,
dark-theme, and 200% zoom review against the deployed private beta and record
the evidence without creating another full report.

## Important Changes

- Hosting decision: use Azure-generated `*.azurestaticapps.net` and
  `*.azurecontainerapps.io` HTTPS origins. A purchased custom domain is optional.
- Commerce contract: `App__ReleaseChannel`, `Billing__Mode`, and
  `VITE_BILLING_MODE` are mandatory release controls. The current private beta
  uses `beta_grants`; the first Store release remains `disabled`.
  Its owner-only `beta_developer` entitlement additionally requires protected
  `BetaDeveloperAccess__Enabled`, `Email`, and `ObjectId` values that match the
  signed token. Stripe remains dormant.
- Infrastructure contract: `publicWebOrigin` is optional; Bicep derives it from
  the Static Web Apps `defaultHostname` when absent. `azureMapsAccountName` and
  `staticWebAppSku=Free` preserve the existing beta resources.
- Azure Maps remains in East US, shared resources remain in East US 2, and the
  VNet/PostgreSQL/Container Apps workload uses Central US because the trial did
  not expose PostgreSQL Flexible Server versions in East US 2.
- Release images are tagged with the merged `main` commit and recorded by
  SHA-256 digest in the ignored restricted release record.
- Deployment authentication decision: GitHub's `beta` environment uses a
  federated Azure credential restricted to the environment and `main`, with
  Azure access limited to the beta resource group. No client secret is used.
- External ID decision: the API uses the versioned tenant authority and client-
  ID audience; the SPA uses the friendly CIAM authority and allowlists the GUID
  issuer host. API/SPA registrations have no credentials, and the API accepts
  only tokens carrying delegated `access_as_user`.
- Provider endpoint decision: PVWatts v8 now uses `developer.nlr.gov`; the
  previous NREL domain was retired in May 2026. Existing `Nrel*` configuration
  names remain stable to avoid breaking protected deployment configuration.
- Beta MFA decision: Security Defaults is disabled only in the beta External ID
  tenant and is replaced by the enabled `CSI Beta - Require MFA` Conditional
  Access policy for all users of only Civil Site Intelligence Web.
- Store-release control: the initial draft is private, U.S.-only, Free-only,
  not discoverable, and held from publishing until the publisher selects
  `Publish now` after certification.
- The report API remains backward compatible. Entitlement persistence adds a
  nullable immutable External ID object-ID field; a new EF migration applies the
  column and unique index without changing report contracts.
- Module retry is an immutable derivation, not an in-place update. Report JSON
  now has nullable `derivedFromReportId` and `snapshotReason`; unchanged evidence
  files are copied only after SHA-256 verification. No relational migration is
  needed for these JSON fields.
- The NBI job can read an existing private Blob or download an allowlisted
  official FHWA ZIP from `www.fhwa.dot.gov`, extract exactly one data file, and
  stage it through managed identity to private Blob Storage before import.
- Parallel database reads performed by providers must use
  `IDbContextFactory<CivilSiteDbContext>` rather than the report repository's
  scoped context. Source-contract schema fields must be materialized while the
  owning `JsonDocument` is alive.
- FHWA `LAT_016` and `LONG_017` use packed degrees/minutes/seconds with a
  `1,000,000` degree factor for both fields. Longitude is stored west-negative.
- ArcGIS error documents are source failures, never evidence of `no_data`.
  NWI currently requires qualified `Wetlands.*` output fields and bounded
  geometry generalization for reliable radius queries. Because its count and
  feature queries are separate live requests, a snapshot reports at least the
  number of feature records it actually stores and warns when the responses
  differ.
- Local Context isolates every subsource exception. Source endpoint or schema
  changes remain unavailable until the pinned contract is deliberately reviewed.

## Known Issues

- ACR Tasks is disabled for this trial subscription (`TasksOperationsNotAllowed`).
  The verified fallback is local Docker build plus authenticated push to ACR.
- The corrected FHWA import and targeted Houston Transportation retry are live.
  Targeted Houston Wetlands also returns live NWI evidence. Its pre-count-fix
  derived snapshot correctly remains immutable with the observed eight-versus-
  nine summary/detail mismatch; future snapshots use the deployed reconciliation
  rule. The original 18 matrix snapshots retain their historical results.
- TxDOT roadway/project endpoints return `Service ... not started`. Several
  other pilot contracts remain pending or degraded and require manual review.
- Source-monitor network timeouts remain isolated and expected when official
  endpoints are slow. Log-query alerts are still disabled pending deliberate
  KQL validation.
- The Partner Center draft is intentionally incomplete. Hosted legal URLs,
  real screenshots, a package, and a protected certification account require a
  separately approved production release candidate. Partner Center already
  reports the IARC rating step complete.
- The trial credit expiry is a time limit. Do not upgrade billing without the
  publisher's explicit approval at that time.
- The targeted Transportation and Wetlands checks pass. Accessibility,
  load/security/failure,
  billing, deletion, backup/restore, checksum parity, professional/legal review,
  Store certification, and the seven-day soak remain incomplete.

## Key References

- [Documentation index](../README.md)
- [Product requirements](../product/requirements.md)
- [Architecture](../engineering/architecture.md)
- [Development phases](../product/development-phases.md)
- [Implementation status](implementation-status.md)
- [Owner release checklist](owner-release-checklist.md)
- [Deployment runbook](../operations/deployment.md)
- [Microsoft Store release guide](microsoft-store-release.md)
- [AI-agent instructions](../../AGENTS.md)

Last reviewed: 2026-08-28
