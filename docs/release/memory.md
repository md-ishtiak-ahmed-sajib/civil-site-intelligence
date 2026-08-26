# Current Project Memory

This is the concise handoff for the next development session. Source code and
[implementation status](implementation-status.md) remain authoritative when a
statement here becomes stale.

## Completed Since Last Update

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
  worker, PDF, migration, import, and release-operations images in Free-only
  mode. Stripe and Beta Pro remain disabled.
- Corrected deployed JWT scope handling, changed the worker runtime to include
  the ASP.NET shared framework, fixed source-contract JSON lifetime handling,
  and isolated Transportation provider EF work from the report repository
  context. Each fix passed all required pull-request checks before merge.
- Verified API liveness/readiness, exact-origin CORS, invalid-token rejection,
  disabled demo authentication, an authenticated Houston report, static map,
  offline save, PDF generation, and Toronto rejection without quota use.

## Current Status

The Free-only Azure beta remains deployed and usable at
`https://happy-field-07fb5640f.7.azurestaticapps.net`. Shared resources remain
in East US/East US 2 and the location-bound workload is healthy in Central US.
The owner can sign in, the API and worker are running, PostgreSQL/PostGIS,
Service Bus, private Blob access, PDF rendering, telemetry, and migration jobs
are provisioned, and a Houston report processed successfully.

This is a disposable private beta, not production. Transportation remains
unavailable until an approved FHWA import is loaded. Pro modules intentionally
return `not_entitled` because the live deployment still uses disabled billing.
Owner-only Beta Developer Pro is implemented and its protected owner identity
binding is ready, but it is not live because the required AirNow/NLR provider
keys and reviewed `beta_grants` rollout remain incomplete. Partner Center
contains an incomplete private draft; nothing has
been submitted or published.

The Azure portal showed USD $199.78 trial credit remaining, expiring September
21, 2026. Pay-as-you-go is not enabled and must not be enabled during beta
without explicit financial approval.

## Current Work

- Obtain AirNow/NLR keys through their official registration processes, store
  them only as protected beta secrets, then review and deploy the owner-only
  `beta_grants` configuration.
- Obtain, checksum, approve, and import the current official FHWA and FDOT
  datasets.
- Run the remaining 18-site, accessibility, load, provider-failure,
  cross-user, restore, deletion, and checksum-parity validation against the
  deployed image digests.
- Validate and enable log-query alerts only after their KQL tables/queries are
  confirmed. Complete source, civil/environmental, privacy, and legal review.
- Finish Partner Center URLs, screenshots, package, protected certification
  credential, certification, private release, and seven-day soak only after a
  separate production approval.

## Next Task

Obtain and protect the AirNow/NLR keys, then run the reviewed Beta Developer Pro
deployment using images rebuilt from the approved NLR-domain transition.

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
- Parallel database reads performed by providers must use
  `IDbContextFactory<CivilSiteDbContext>` rather than the report repository's
  scoped context. Source-contract schema fields must be materialized while the
  owning `JsonDocument` is alive.

## Known Issues

- ACR Tasks is disabled for this trial subscription (`TasksOperationsNotAllowed`).
  The verified fallback is local Docker build plus authenticated push to ACR.
- FHWA and FDOT imports are not loaded; Transportation therefore reports a
  retryable dataset-required status. AirNow/NLR keys are absent, so the live
  Beta Pro deployment remains disabled even though the protected owner identity
  binding is now ready.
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

Last reviewed: 2026-08-26
