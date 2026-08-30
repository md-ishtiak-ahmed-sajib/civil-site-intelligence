# Owner release checklist

This is the single handoff checklist for moving Civil Site Intelligence from the
locally verified release candidate to a hidden Microsoft Store release. Complete
the linked runbooks for the detailed procedures.

Do **not** write passwords, API keys, access tokens, connection strings,
certification credentials, private reviewer details, or signing material in this
file, a Git issue, or a pull request. Record only `Ready`, `Blocked`, or
`Approved` and a link or identifier for evidence stored in the restricted release
record.

## Current release state

- Repository-controlled Free-beta foundation: **merged to `main` after all
  required pull-request, CI, container, and security checks passed**.
- Azure deployment: **Disposable owner-only Developer Beta Pro is running — owner sign-in,
  API/worker, PostgreSQL/PostGIS, Service Bus, private Blob access, Maps, PDF,
  telemetry, migration, report generation, offline save, and U.S. rejection
  have smoke-test evidence. The interactive-map remediation and FHWA/FDOT
  imports are deployed. The final validation PWA rollout completed successfully
  and its health/legal routes were rechecked; Stripe remains disabled**.
- Source and professional approval: **Blocked — reviewers not arranged**.
- Legal/privacy approval: **Blocked — qualified review not arranged**.
- Store submission: **Draft prepared — certification remains blocked by the
  deployed application, assets, legal approvals, and test account**.
- Public discoverability: prohibited until every section below is approved.

## 1. Publisher and account ownership

- [x] Verify that the Partner Center reservation for **Civil Site Intelligence**
  is active.
- [x] Verify or create the Partner Center **Company** account required for the
  publisher/trading name `Sajib-Civil-Engineer-BD`.
- [x] Approve the stable Azure-generated production HTTPS hostname used by the PWA.
- [x] Record the monitored operations/budget email in the restricted release
  record.
- [x] Confirm access to an Azure subscription and the production tenant.
- [x] Approve East US 2 for shared beta resources and Central US for the
  location-bound beta workload; Azure Maps remains in East US.
- [x] Approve the default monthly Azure budget of USD $100 and alerts at 50%,
  80%, and 100%, or record an approved replacement budget.

Evidence: `Ready — verified 2026-08-22; detailed Azure resource identifiers
remain in the restricted release record`

## 2. Production HTTPS origins and public pages

- [x] Select the Azure-provided `*.azurestaticapps.net` hostname for the PWA and
  `*.azurecontainerapps.io` hostname for the API; no separate domain purchase is
  required.
- [x] Record and HTTPS-check the generated beta PWA hostname.
- [ ] Record the generated production PWA and API hostnames after deployment.
- [x] Configure and validate HTTPS for both beta origins.
- [ ] Finalize and host the approved `/privacy`, `/terms`, `/support`, and
  `/account-data` pages on the production origin.
- [ ] Replace every effective-date, origin, retention, support, privacy, and
  terms placeholder in the public documents.
- [ ] Confirm that the manifest `id`, `start_url`, and `scope` use the stable
  production origin.

Evidence: `Blocked — generated production origins and approved legal pages required`

## 3. Azure, identity, and application configuration

Follow the [deployment runbook](../operations/deployment.md). Store secrets in Key Vault and use managed
identities or protected GitHub OIDC environments. Frontend `VITE_*` values are
public build configuration and must never contain secrets.

- [x] Azure subscription and required resource providers are available.
- [x] Protected GitHub `beta` and `production` environments exist and restrict
  deployment to `main`; beta uses passwordless Azure OIDC scoped to the beta
  resource group. After transfer to the private `Sajib-Civil-Engineer-BD`
  organization, the beta federated subject was updated and a protected
  what-if/deployment succeeded; production remains without OIDC access.
- [ ] Configure production OIDC only after a separate production-deployment
  approval.
- [x] Create the United States Entra External ID beta tenant.
- [x] Register single-tenant API and SPA applications without credentials;
  expose, pre-authorize, and grant tenant-wide consent only to delegated
  `access_as_user`.
- [x] Configure the exact beta SPA redirect and the SPA-only
  `CSI_Beta_SignUpSignIn` email/password flow with email and display name.
- [x] Enable Email OTP for all users as the approved password-reset/MFA method.
- [x] After explicit approval, replace tenant Security Defaults with an
  app-scoped Conditional Access policy that requires MFA for the beta Web app.
- [x] Complete the first owner-controlled password and email-code MFA test; the
  authorization result reached the exact beta `/app` redirect.
- [ ] Personal Microsoft-account federation remains deferred and is not part of
  beta authentication.
- [x] Azure Maps beta account and public client ID are recorded with local/key
  authentication disabled.
- [x] Azure Maps API role assignment and browser configuration are configured
  in beta.
- [x] Commerce decision recorded: the current private beta uses `beta_grants`
  for one owner-only developer entitlement; the first Store release remains
  Free-only with billing disabled. Stripe is inactive.
- [x] PostgreSQL/PostGIS, private Blob Storage, Service Bus, PDF renderer,
  Application Insights, Key Vault, managed identities, DNS, and certificates are
  configured in beta.
- [x] The NWS User-Agent contains the product/version and a monitored
  HTTPS or email contact.
- [x] The trusted Container Apps proxy network is recorded and verified in beta.
- [x] `Worker__RunInApi=false` and `Development__DemoPlan` is absent in the
  deployed beta.
- [x] The private beta deploys the restricted release-operations image/job for
  expiring tester grants and separately provisions the configured owner-bound
  Developer Beta Pro entitlement. Grant approvals remain recorded outside Git.
- [x] Resolve and record the owner's immutable External ID object ID in the
  protected `beta` environment; enable owner developer access only with the
  exact protected email/object ID and `beta_grants` mode. Do not place either
  value in source, logs, reports, or client bundles.
- [x] Deploy `BetaDeveloperAccess__Unlimited=true` only with the existing
  protected owner entitlement, verify the two unlimited usage flags, and prove
  invited/Free/production identities retain their normal limits.
- [ ] The production Store deployment omits the beta grant job and uses
  `Billing__Mode=disabled`.

The production API must pass startup validation for these configuration names:

- `ConnectionStrings__Postgres`
- `App__ReleaseChannel` and `Billing__Mode`
- `BetaDeveloperAccess__Enabled`, `BetaDeveloperAccess__Email`,
  `BetaDeveloperAccess__ObjectId`, and `BetaDeveloperAccess__Unlimited` only
  for an approved owner Beta Pro rollout
- `Authentication__Authority` and `Authentication__Audience`
- `App__PublicUrl`
- `AzureMaps__ClientId`
- `Storage__ServiceUri`
- `ServiceBus__FullyQualifiedNamespace`
- `PdfRenderer__BaseUrl`
- `APPLICATIONINSIGHTS_CONNECTION_STRING`
- `Providers__NwsUserAgent`
- `Providers__AirNowApiKey` and `Providers__NrelApiKey` when Pro modules are enabled
- `Stripe__SecretKey`, `Stripe__WebhookSecret`, and `Stripe__ProPriceId` only in a future `stripe` release
- `Proxy__KnownNetwork`

The production PWA must be built with:

- `VITE_API_BASE_URL`
- `VITE_BILLING_MODE`
- `VITE_AZURE_MAPS_CLIENT_ID`
- `VITE_ENTRA_CLIENT_ID`, `VITE_ENTRA_AUTHORITY`,
  `VITE_ENTRA_ISSUER_HOST`, and `VITE_ENTRA_API_SCOPE`
- `VITE_ENTRA_REDIRECT_URI`
- `VITE_PRIVACY_URL`, `VITE_TERMS_URL`, and `VITE_SUPPORT_URL`
- `VITE_ENABLE_DEMO_AUTH=false`

Evidence: `In progress — the private beta stack is deployed from reviewed
main using digest-pinned images. External ID MFA and delegated API access,
health/readiness, exact-origin access, migration, queue processing, Houston
partial report, static map/offline save, PDF, and Toronto rejection are
verified. Owner-only Developer Beta Pro and protected AirNow/NLR configuration
are live; Stripe is disabled. Owner-only unlimited usage is deployed and
verified in the Account/UI/API contract. FDOT and FHWA are imported, the
interactive map renders in Edge, and the persistent NBI job has no
schema-approval authority. Production remains open.`

## 4. Public-source credentials, imports, and approvals

Follow the [source-contract register](../operations/source-contracts.md). A detected source change must
remain unavailable until deliberately reviewed; monitoring must never approve a
replacement automatically.

- [x] Obtain the EPA AirNow API key and store it only through protected beta configuration/Key Vault.
- [x] Obtain the NLR Developer Network API key and store it only through protected beta configuration/Key Vault. The protected configuration key remains `NREL_API_KEY` for backward compatibility.
- [x] Download the current official FHWA NBI/SNBI release, record its source URL,
  year, SHA-256, and terms, upload it to private Blob Storage, and approve its
  first schema deliberately.
- [x] Review the current official FDOT RCI/AADT source, record its source URL,
  effective date, SHA-256, and terms, and approve its first schema deliberately.
- [ ] Review and approve every enabled local-source endpoint, safe-field mapping,
  geometry, year, attribution, redistribution condition, and schema checksum.
- [x] Import FHWA before Transportation is considered beta-ready. FDOT is active;
  keep future weekly releases fail-closed on schema change.
- [ ] Enable weekly source monitoring in alert-only mode and test schema-change
  alerts.
- [ ] Complete commercial-use, attribution, redistribution, disclaimer, privacy,
  and rate-limit review for every enabled provider.

Evidence: `Partial — protected AirNow/NLR configuration is deployed. FDOT
version 2026-08-26 imported 102,422 records. The corrected FHWA 2025 import
activated 623,173 usable records and skipped 1,020 rows without required
identity/coordinates after deliberate schema approval. Both persistent import
paths are fail-closed on future schema change.
Qualified source/legal review remains open.`

## 5. Release-candidate validation

Use the [golden-site matrix](../quality/golden-site-matrix.md) and retain evidence against the exact
release commit and deployed image digests.

- [x] Run all 18 golden locations across all 15 modules and six local pilots.
- [x] Verify Alaska, Hawaii, Puerto Rico, another U.S. territory, border/coastal
  behavior, and Toronto rejection.
- [ ] Run provider timeout, malformed response, rate limit, schema change,
  pagination, circuit-breaker, duplicate-job, and total-outage tests.
- [ ] Run cross-user report/artifact access and telemetry-redaction tests.
- [ ] Verify Free quotas, beta-grant creation/expiry/revocation, production
  rejection of beta/development entitlements, disabled billing routes, and
  deletion retry. Stripe-event scenarios move to the gate for any future
  `stripe` release.
- [ ] Verify PostgreSQL restore, Blob recovery, account deletion, and offline
  cleanup.
- [x] Capture the restricted `database-manifest` baseline and the
  successful `blob-recovery-canary` checksum output; neither record may contain
  user identifiers or artifact paths.
- [ ] Verify snapshot ID, units, source versions, and SHA-256 parity across the
  UI, static map, PDF, CSV, GeoJSON, evidence artifacts, and offline copy.
- [ ] Complete keyboard, screen-reader, Windows high-contrast, dark-theme, and
  200% zoom review.
- [ ] Confirm report orchestration p95 below 90 seconds, desktop Lighthouse at
  least 90, PDF success at least 99%, and hard report failure below 2%.

Evidence: `In progress — initial owner sign-in, Houston partial report, static
map/offline save, PDF, Free quota accounting, Toronto rejection, live keyboard
focus/dark-theme/compact-layout checks, and nine Playwright/axe scenarios pass.
Automated coverage includes map failure/retry, forced colors, reduced motion,
offline evidence, and derived immutable retry. The post-fix 18-site run and
Toronto rejection completed; queue/dead-letter state returned to zero. The run
proved Transportation recovery but exposed obsolete Wetlands cache entries;
the targeted cache revision passed all 14 checks and is deployed, but a newly
authorized live Wetlands snapshot remains required. The restricted database
manifest baseline and Blob recovery canary passed. Manual screen-reader and
200% zoom review, load, cross-user authorization, PostgreSQL restore, deletion,
and complete parity evidence remain required.`

## 6. Human approval

- [ ] Obtain qualified civil/environmental approval using
  [professional-review checklist](../quality/professional-review.md).
- [ ] Obtain qualified privacy/legal approval for retention, international
  processing, subscriptions, refunds, tax, warranty, liability, governing law,
  and dispute terms.
- [ ] Approve the public privacy policy and terms with final effective dates.
- [ ] Store signatures and private reviewer details in the restricted release
  record, not Git.

Evidence: `Blocked — reviewers not arranged`

## 7. Microsoft Store and hidden release

Follow the [Microsoft Store release guide](microsoft-store-release.md) and
[Store submission draft](store-submission-draft.md).

- [ ] Run Lighthouse and PWABuilder against the production origin.
- [ ] Generate the Windows Store package with the reserved Partner Center
  identity and verify its manifest.
- [x] Create the private, U.S.-only, Free-only Partner Center draft for the
  owner's Microsoft account and enable a manual publishing hold.
- [x] Save the English (United States) description, feature list, publisher
  attribution, and Free-only certification instructions.
- [x] Complete the IARC questionnaire and retain the generated Everyone/3+
  ratings shown by Partner Center.
- [ ] Add final privacy/support URLs, Store icons, and at least four current
  production screenshots.
- [ ] Provide a working Free certification account privately in Partner Center.
- [ ] Test clean install, launch, authentication, disabled billing, report generation,
  PDF/export, offline mode, update, protocol/shortcut launch, and uninstall.
- [ ] Submit with hidden/direct-link availability and allow Microsoft to sign the
  certified MSIX.
- [ ] Complete seven consecutive production-soak days with no unresolved
  security, billing, deletion, provider-contract, monitoring, queue, or PDF
  incident.
- [ ] Record final approval before enabling public discoverability.

Evidence: `Blocked — production origin and preceding approvals required`

## Release authorization

Public release is authorized only when every checkbox above is complete and the
restricted release record identifies the release commit, image digests, package
SHA-256, Store submission, reviewer approvals, and publisher approval.
