# Security, privacy, and engineering interpretation

## Data classification

Account identifiers, saved coordinates/addresses, company branding, entitlement
metadata, and report artifacts are private tenant data. Billing customer
identifiers become applicable private data only if a future Stripe release is
enabled. Public-source responses are retained only as normalized observations,
evidence metadata, and checksums unless source terms explicitly allow caching
the original payload.

## Controls

- Upstream credentials remain server-side in Key Vault. Stripe credentials are
  absent unless a future `stripe` release is explicitly approved.
- Azure Maps browser access uses short-lived Entra-backed tokens.
- Every cloud query is scoped to the authenticated user. Effective Pro access
  also requires a matching commerce mode and entitlement source. Private-beta
  invited grants require a valid expiry. The owner-only developer entitlement
  requires the beta channel, `beta_grants`, and exact matching signed/configured
  External ID email and immutable object ID; browser headers and display names
  are not trusted. Production cannot run `beta_grants`, and Stripe routes remain
  unavailable outside `stripe` mode.
- Account export omits Stripe customer/subscription IDs. Account deletion
  cancels an active subscription before removing application data only in
  `stripe` mode; otherwise it performs application cleanup directly when no
  Stripe subscription is linked. A linked subscription in another mode blocks
  deletion instead of orphaning a charge. Cancellation or cleanup failure
  produces a retryable failure and retains enough state for safe retry.
- Logout/account deletion must clear IndexedDB offline snapshots on every device where the user performs the action. Remote device caches cannot be erased by the service and this must be disclosed.
- Evidence stores retrieval time, source URL, coverage, effective date where present, units, response checksum, and provider disclaimer.
- AirNow, NREL, and other enabled-provider credentials stay in Key Vault and are
  exposed to Container Apps only as managed-identity secret references. Their
  secrets are required only when Pro modules can run. NOAA 1991–2020 normals
  use the official no-auth Common Access service. The NWS User-Agent must
  contain a monitored product contact.
- Foreign coordinates are rejected by Census geography before quota or queue creation. AirNow partner records are independently filtered to U.S. state and territory codes before normalization.
- Stripe-mode users in `past_due` state retain Pro for one seven-day grace
  period. This logic is implemented but is inactive in the private beta and
  first Free-only Store release.
- CI fails every container build when Grype finds a High or Critical vulnerability with an available fix. The complete scan result, including findings that the upstream distribution currently marks as unfixed, is retained with the image SBOM and provenance for review. Release approval requires reviewing those unfixed findings against the service exposure and updating the pinned base image or browser as soon as a supported fix exists.

## Provisional retention schedule

- Active account and report data: until user deletion.
- PostgreSQL and Blob recovery: 14 days.
- Diagnostics and security logs: 30 days.
- Stripe webhook audit records, if Stripe is later enabled: 24 months without card details.
- Successfully deleted active data: immediate removal; recovery copies expire within 14 days.

These values require qualified legal approval before publication.

## Interpretation boundary

Attention flags are deterministic prompts to review source-specific facts. They do not infer bearing capacity, foundation suitability, jurisdictional compliance, environmental liability, or absence of flood risk. `no_data`, `outside_coverage`, `temporarily_unavailable`, and `failed` are distinct states and must stay distinct in UI, exports, telemetry, and support communication.

Before beta, commission legal review of privacy/terms/disclaimers, data-source
terms, trademark/brand clearance, beta-entitlement disclosures, and a documented
incident/deletion request process. Stripe disclosures move to the gate for any
future paid release.
