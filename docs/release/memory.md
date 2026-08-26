# Current Project Memory

This is the concise handoff for the next development session. Source code and
[implementation status](implementation-status.md) remain authoritative when a
statement here becomes stale.

## Completed Since Last Update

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
are provisioned, and a Houston report processed successfully.

This is a disposable private beta, not production. Owner-only Developer Beta Pro
is live with normal Pro quotas and no payment collection. Older reports retain
their historical `not_entitled` results. Transportation remains unavailable in
those reports until the reviewed FHWA file is imported into Azure. FDOT data is
active for Florida Local Context. The currently deployed PWA still has the
confirmed Azure Maps CSP defect; the tested fix is not live until this branch is
reviewed and deployed. Partner Center contains an incomplete private draft;
nothing has been submitted or published.

The Azure portal showed USD $199.78 trial credit remaining, expiring September
21, 2026. Pay-as-you-go is not enabled and must not be enabled during beta
without explicit financial approval.

## Current Work

- Review and deploy the map, immutable-retry, accessibility, and operation-error
  remediation from this branch using immutable image digests.
- Stage the reviewed FHWA 2025 file through the managed-identity NBI job, approve
  the observed schema once, import it, and restore the job without approval.
- Run the remaining 18-site, accessibility, load, provider-failure,
  cross-user, restore, deletion, and checksum-parity validation against the
  deployed image digests.
- Validate and enable log-query alerts only after their KQL tables/queries are
  confirmed. Complete source, civil/environmental, privacy, and legal review.
- Finish Partner Center URLs, screenshots, package, protected certification
  credential, certification, private release, and seven-day soak only after a
  separate production approval.

## Next Task

Open a reviewed pull request for the live-beta remediation, require current green
checks, then deploy the PWA/API/worker/NBI images and run the FHWA import.

## Important Changes

- Hosting decision: use Azure-generated `*.azurestaticapps.net` and
  `*.azurecontainerapps.io` HTTPS origins. A purchased custom domain is optional.
- Commerce contract: `App__ReleaseChannel`, `Billing__Mode`, and
  `VITE_BILLING_MODE` are mandatory release controls. The current live beta and
  first Store release use `disabled`; a reviewed beta may use `beta_grants`.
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

## Known Issues

- ACR Tasks is disabled for this trial subscription (`TasksOperationsNotAllowed`).
  The verified fallback is local Docker build plus authenticated push to ACR.
- The deployed PWA's CSP omits the Azure Maps apex host, so interactive basemaps
  can appear blank. The branch fix is verified locally but not yet deployed.
- FHWA is reviewed and locally proven but not yet loaded into the beta database;
  Transportation therefore reports a retryable dataset-required status. FDOT
  is loaded. Protected AirNow/NLR configuration and Developer Beta Pro are live.
- Source-monitor network timeouts remain isolated and expected when official
  endpoints are slow. Log-query alerts are still disabled pending deliberate
  KQL validation.
- The Partner Center draft is intentionally incomplete. Hosted legal URLs,
  real screenshots, a package, and a protected certification account require a
  separately approved production release candidate. Partner Center already
  reports the IARC rating step complete.
- The trial credit expiry is a time limit. Do not upgrade billing without the
  publisher's explicit approval at that time.
- Deployed 18-site, accessibility, load/security/failure, billing, deletion,
  backup/restore, checksum-parity, professional, legal, Store certification,
  and seven-day-soak evidence remains incomplete.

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

Last reviewed: 2026-08-27
