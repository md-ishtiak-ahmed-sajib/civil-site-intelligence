# Current Project Memory

This is the concise handoff for the next development session. Source code and
[implementation status](implementation-status.md) remain authoritative when a
statement here becomes stale.

## Completed Since Last Update

- Deployed the reviewed map/report remediation from `main`. Azure Maps renders
  in Edge with a bounded fallback and retry control; module retry creates a new
  immutable snapshot; operation errors, historical entitlements, snapshot
  lineage, and grouped responsive navigation are live.
- Activated protected `beta_grants` configuration. The owner receives
  **Developer Beta Pro** only when the signed External ID email and immutable
  object ID match protected configuration. Stripe remains disabled.
- Activated FDOT RCI version `2026-08-26` with 102,422 roadway records and the
  approved FHWA 2025 import with 624,170 bridge records and 23 skipped invalid
  rows. Persistent import jobs no longer have schema-approval authority.
- Ran the authorized 18-site diagnostic matrix. Nine reports completed and nine
  were partial; every entitled national Pro module ran. This was diagnostic
  evidence, not the required post-fix release rerun.
- Corrected FHWA packed-longitude parsing, NWI field/error handling, and Local
  Context subsource isolation. Quota-free Houston retries confirmed 10 nearby
  FHWA bridges and nine NWI features without changing ancestor snapshots.
- Corrected the live NWI eight-count/nine-feature race so future snapshots
  report at least the number of stored feature details and warn when the two
  authoritative responses disagree.
- Related pull-request CI/security checks, deployment what-if, and rollout
  completed successfully. The digest-pinned beta API and worker are healthy.
- Implemented the approved owner-only unlimited-beta policy on the current
  release branch. It adds fail-closed `BetaDeveloperAccess__Unlimited`
  configuration, explicit usage flags, server-side quota bypass only for the
  configured `beta_developer`, and accurate Account/Projects/Shell wording.
  Local deterministic, browser, contract, Bicep, container, and dependency
  checks pass; this change is not yet deployed.
- Added restricted `database-manifest` and `blob-recovery-canary` release
  operations. They expose no public endpoint or user identifiers and still
  require the beta `beta_grants` job identity. Deployed recovery validation has
  not yet run.

## Current Status

The private Azure beta is usable at
`https://happy-field-07fb5640f.7.azurestaticapps.net`. Shared resources remain
in East US/East US 2, while the location-bound workload runs in Central US.
PostgreSQL/PostGIS, Service Bus, private Blob access, PDF rendering, telemetry,
managed identities, migrations, and imported FHWA/FDOT datasets are active.

This is a disposable private beta, not production. Owner-only Developer Beta
Pro currently has normal Pro limits of 25 report runs per calendar month and
100 projects, with no payment collection. The secure beta-only unlimited
report/project exception is implemented and locally verified on
`codex/complete-live-beta-remediation`, but it is not deployed. Older reports
retain their historical statuses because snapshots are immutable. Partner
Center contains an incomplete private draft; nothing has been submitted or
published.

The Azure trial expires September 21, 2026. Pay-as-you-go must not be enabled
without explicit financial approval.

## Current Work

- Review and merge the locally verified owner-only unlimited beta change, then
  deploy it without weakening signed email/object-ID binding, API rate limits,
  other plans, production, or Store behavior.
- After deployment, run the post-fix 18-site matrix and verify
  PDF/CSV/GeoJSON/static-map/offline checksum parity and performance targets.
- Create the approved temporary Free identity for deployed cross-user,
  deletion, and offline-cleanup validation.
- Complete manual accessibility, injected provider-failure, temporary database
  restore, Blob recovery, telemetry-redaction, and monitoring-alert validation.
- Review pending local-source contracts. TxDOT's configured services remain
  unavailable and must not be replaced automatically.
- Complete source, civil/environmental, privacy, and legal review. Production,
  Store certification, and publication require separate authorization.

## Next Task

Review, merge, and deploy the locally verified owner-only unlimited
private-beta report/project exception. Do not start the post-fix 18-site rerun
until that deployment is verified.

## Important Changes

- Commerce modes remain explicit: `beta_grants` for the private beta,
  `disabled` for the first Free Store release, and dormant `stripe` support for
  a separately approved future release.
- Current owner access requires protected `BetaDeveloperAccess__Enabled`,
  `Email`, and `ObjectId` values matching signed External ID claims. Production,
  `disabled`, and `stripe` modes ignore the entitlement.
- `BetaDeveloperAccess__Unlimited` and the backward-compatible
  `reportsUnlimited`/`projectsUnlimited` `UsageSummary` fields are implemented
  locally. Only the configured beta developer may bypass application quotas;
  API/provider limits and Azure usage monitoring remain. Deployment is pending.
- Restricted `database-manifest` and `blob-recovery-canary` commands emit only
  non-sensitive aggregate counts/checksums and create no public administrative
  endpoint. Their Azure execution remains pending.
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

- The deployed owner developer entitlement still enforces 25 monthly reports
  and 100 projects. The verified source fix has not yet been merged or deployed.
- The original diagnostic matrix retains its historical pre-fix Transportation
  and Wetlands results. A complete post-fix matrix has not run.
- A pre-count-fix Wetlands snapshot correctly remains immutable with its
  observed eight-summary/nine-detail mismatch; future snapshots use the
  deployed reconciliation rule.
- TxDOT roadway/project endpoints report that their services are not started.
  Other pending/degraded local contracts require deliberate review.
- Source-monitor network timeouts remain isolated. Log-query alerts are still
  disabled pending KQL validation.
- Accessibility, load/security/failure, cross-user, deletion, backup/restore,
  checksum parity, professional/legal review, Store certification, and soak
  evidence remain incomplete.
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

Last reviewed: 2026-08-28
