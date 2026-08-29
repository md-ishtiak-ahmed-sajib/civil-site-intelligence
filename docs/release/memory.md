# Current Project Memory

This is the concise handoff for the next development session. Source code and
[implementation status](implementation-status.md) remain authoritative when a
statement here becomes stale.

## Completed Since Last Update

- Deployed the reviewed map/report remediation and owner-only unlimited beta
  access from `main`. Azure Maps renders in Edge; immutable retry, operation
  notices, responsive navigation, and historical-entitlement wording are live.
  The configured owner sees **Developer Beta Pro** with unlimited application
  report/project allowances. Stripe, production, and Store behavior are
  unchanged.
- Activated the corrected FHWA 2025 import (623,173 usable records), FDOT RCI
  `2026-08-26` import (102,422 records), and protected AirNow/NLR inputs.
  Persistent import jobs no longer have schema-approval authority.
- Ran the authorized post-fix 18-site matrix. Nine reports completed and nine
  were partial only because pilot Local Context sources were unavailable. The
  Transportation fix is visible across the matrix. Toronto was rejected before
  report creation and did not change usage.
- Ran the restricted database manifest and Blob version-recovery canary. Both
  completed through managed identity; their output contained aggregate
  counts/checksums and no user identifiers or artifact paths.
- The post-fix run exposed obsolete 30-day Wetlands result-cache entries from
  before the NWI parser correction. A provider-specific Wetlands cache revision
  is locally verified in PR #25, but every GitHub check was cancelled before
  runner startup by the account's Actions spending/payment limit.

## Current Status

The private Azure beta is usable at
`https://happy-field-07fb5640f.7.azurestaticapps.net`. Shared resources remain
in East US/East US 2, while the location-bound workload runs in Central US.
PostgreSQL/PostGIS, Service Bus, private Blob access, PDF rendering, telemetry,
managed identities, migrations, and imported FHWA/FDOT datasets are active.

This is a disposable private beta, not production. Owner-only Developer Beta
Pro has no application report/project quota and collects no payment. API rate
limits, provider limits, Azure trial usage, and security controls still apply.
Older reports retain their historical statuses because snapshots are
immutable. Partner Center contains an incomplete private draft; nothing has
been submitted or published.

The Azure trial expires September 21, 2026. Pay-as-you-go must not be enabled
without explicit financial approval.

## Current Work

- Restore GitHub Actions execution, rerun PR #25, and merge/deploy the
  Wetlands-only cache revision only after required checks are green.
- After that deployment, verify a newly authorized Wetlands snapshot rather
  than changing any existing immutable report.
- Complete PDF/CSV/GeoJSON/static-map/offline checksum parity and performance
  targets against the final release candidate.
- Create the approved temporary Free identity for deployed cross-user,
  deletion, and offline-cleanup validation.
- Complete manual accessibility, injected provider-failure, temporary database
  restore, Blob recovery, telemetry-redaction, and monitoring-alert validation.
- Review pending local-source contracts. TxDOT's configured services remain
  unavailable and must not be replaced automatically.
- Complete source, civil/environmental, privacy, and legal review. Production,
  Store certification, and publication require separate authorization.

## Next Task

Resolve the GitHub Actions spending/payment block, rerun PR #25, and merge and
deploy the Wetlands cache revision only after the required checks pass.

## Important Changes

- Commerce modes remain explicit: `beta_grants` for the private beta,
  `disabled` for the first Free Store release, and dormant `stripe` support for
  a separately approved future release.
- Current owner access requires protected `BetaDeveloperAccess__Enabled`,
  `Email`, and `ObjectId` values matching signed External ID claims. Production,
  `disabled`, and `stripe` modes ignore the entitlement.
- `BetaDeveloperAccess__Unlimited` and the backward-compatible
  `reportsUnlimited`/`projectsUnlimited` `UsageSummary` fields are deployed.
  Only the configured beta developer bypasses application quotas; API/provider
  limits and Azure usage monitoring remain.
- Restricted `database-manifest` and `blob-recovery-canary` commands emit only
  non-sensitive aggregate counts/checksums and create no public administrative
  endpoint. Both commands passed in Azure; full PostgreSQL backup restore is
  still separate work.
- Provider result-cache keys can carry adapter-specific schema revisions. PR
  #25 assigns Wetlands revision 2 so pre-parser-fix `no_data` results are not
  reused while other valid provider caches remain intact. It is not merged or
  deployed.
- Module retry is an immutable, quota-free derivation. It records
  `derivedFromReportId` and `snapshotReason` and copies unchanged artifacts only
  after SHA-256 verification.
- The interactive map obtains a short-lived token from the API and loads Azure
  Maps directly. The CSP allows the Azure Maps root and subdomain hosts, and a
  failed map must leave a usable coordinate/radius fallback.
- FHWA coordinates use a `1,000,000` packed-degree factor for both latitude and
  longitude; longitude is west-negative. ArcGIS error documents are provider
  failures, never evidence of `no_data`.
- Local Context isolates subsource failures. Endpoint/schema changes remain
  unavailable until deliberately reviewed.
- ACR Tasks is unavailable on the trial subscription; the verified fallback is
  a local non-root Docker build followed by authenticated ACR push and
  digest-pinned deployment.

## Known Issues

- GitHub Actions currently cancels PR jobs before runner startup because the
  account spending/payment limit is blocking workflow execution. PR #25 cannot
  satisfy the green-check merge gate until that external setting is resolved.
- The post-fix matrix proved Transportation recovery, but all Wetlands modules
  reused validly stored yet obsolete pre-parser-fix cache entries. PR #25 fixes
  cache selection; its deployed behavior still needs a newly authorized
  snapshot after rollout.
- A pre-count-fix Wetlands snapshot correctly remains immutable with its
  observed eight-summary/nine-detail mismatch; future snapshots use the
  deployed reconciliation rule.
- TxDOT roadway/project endpoints report that their services are not started.
  Other pending/degraded local contracts require deliberate review.
- Source-monitor network timeouts remain isolated. Log-query alerts are still
  disabled pending KQL validation.
- Pilot Local Context sources remain unavailable and require deliberate
  contract/source review; no automatic replacement is allowed.
- Manual screen-reader/200% zoom, load/security/failure, cross-user, deletion,
  PostgreSQL restore, full checksum parity, professional/legal review, Store
  certification, and soak evidence remain incomplete.
- The trial expiry is a time limit. Do not upgrade billing automatically.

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

Last reviewed: 2026-08-29
