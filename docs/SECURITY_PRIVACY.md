# Security, privacy, and engineering interpretation

## Data classification

Account identifiers, saved coordinates/addresses, company branding, billing customer identifiers, and report artifacts are private tenant data. Public-source responses are retained only as normalized observations, evidence metadata, and checksums unless source terms explicitly allow caching the original payload.

## Controls

- Upstream and Stripe credentials remain server-side in Key Vault.
- Azure Maps browser access uses short-lived Entra-backed tokens.
- Every cloud query is scoped to the authenticated user; Stripe events are signature-checked and event IDs are idempotently recorded.
- Account export omits Stripe customer/subscription IDs. Account deletion removes application projects, reports, and entitlement metadata; users must cancel an active subscription before deletion, while Stripe may retain legally required billing records under its own retention policy.
- Logout/account deletion must clear IndexedDB offline snapshots on every device where the user performs the action. Remote device caches cannot be erased by the service and this must be disclosed.
- Evidence stores retrieval time, source URL, coverage, effective date where present, units, response checksum, and provider disclaimer.
- AirNow, NREL, Stripe, and other credentials stay in Key Vault and are exposed to Container Apps only as managed-identity secret references. NOAA 1991–2020 normals use the official no-auth Common Access service. The NWS User-Agent must contain a monitored product contact.
- Foreign coordinates are rejected by Census geography before quota or queue creation. AirNow partner records are independently filtered to U.S. state and territory codes before normalization.

## Interpretation boundary

Attention flags are deterministic prompts to review source-specific facts. They do not infer bearing capacity, foundation suitability, jurisdictional compliance, environmental liability, or absence of flood risk. `no_data`, `outside_coverage`, `temporarily_unavailable`, and `failed` are distinct states and must stay distinct in UI, exports, telemetry, and support communication.

Before beta, commission legal review of privacy/terms/disclaimers, data-source terms, trademark/brand clearance, Stripe disclosures, and a documented incident/deletion request process.
