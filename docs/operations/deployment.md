# Deployment runbook

Use this runbook with the [local development guide](../engineering/local-development.md),
[privacy policy source](../legal/privacy-policy.md), and
[code-signing policy](../release/code-signing-policy.md).

## Environment inventory

Use separate `beta` and `production` resource groups. Local Development does
not require Azure. Use East US 2 unless a required service is unavailable.
The current trial subscription exposes no PostgreSQL Flexible Server versions
in East US 2. Beta shared resources remain in East US 2, while the VNet,
PostgreSQL, Container Apps, and Container Apps jobs use Central US. The
existing Azure Maps account remains in East US and is referenced as an
existing resource.
Create the default monthly budget, bootstrap a Basic Azure Container Registry,
build and push immutable image digests, and then deploy the application
template. The publisher can deliberately override `monthlyBudgetUsd` before
deployment. Do not upgrade the Azure trial during beta without explicit
financial approval.

The current Free-only beta is deployed at
`https://happy-field-07fb5640f.7.azurestaticapps.net`; its API, worker,
PostgreSQL/PostGIS, Service Bus, private Blob endpoint, PDF renderer, and jobs
run in Central US. `/health/live` and `/health/ready` are healthy. This is a
disposable beta and must not be described as production or Store-ready.

```powershell
az deployment sub create `
  --location eastus2 `
  --template-file infra/budget.bicep `
  --parameters resourceGroupName=<resource-group> environmentName=beta monthlyBudgetUsd=100 alertEmail=<monitored-email>
```

```powershell
az deployment group create `
  --resource-group <resource-group> `
  --template-file infra/bootstrap.bicep `
  --parameters containerRegistryName=<globally-unique-acr-name> environmentName=beta
```

Azure trials can reject ACR Tasks with `TasksOperationsNotAllowed`. When that
occurs, do not upgrade billing solely for remote builds. Check out the exact
reviewed `main` commit, use local Docker to build each declared Dockerfile, tag
every image with that full commit, authenticate with `az acr login`, push the
images, and record the resulting registry SHA-256 digests. Never deploy mutable
tags.

```powershell
az deployment group create `
  --resource-group <resource-group> `
  --template-file infra/main.bicep `
  --parameters location=eastus2 workloadLocation=centralus environmentName=beta billingMode=disabled staticWebAppSku=Free apiImage=<registry/api@sha256:...> workerImage=<registry/worker@sha256:...> pdfRendererImage=<registry/pdf-renderer@sha256:...> migrationImage=<registry/db-migrate@sha256:...> fdotIngestImage=<registry/fdot-ingest@sha256:...> nbiIngestImage=<registry/nbi-ingest@sha256:...> releaseOpsImage=<registry/release-ops@sha256:...> containerRegistryName=<acr-name> azureMapsAccountName=<existing-maps-account> postgresAdminLogin=<admin> postgresAdminPassword=<secret> entraApiAuthority=<api-authority> entraAudience=<audience> alertEmail=<monitored-email> nwsUserAgent="CivilSiteIntelligence/1.0 (+mailto:ishtiaksajib.duengg@bec.edu.bd)"
```

The protected [Azure release workflow](../../.github/workflows/azure-release.yml)
performs the same validation, Bicep compilation, `what-if`, optional deployment,
and PWA upload using GitHub-to-Azure OIDC. It must run from reviewed `main`.

The template provisions the service boundary. Complete these controlled post-deployment actions:

1. Bicep grants AcrPull to separate API, worker, PDF, and scheduled-import workloads. Keep image references pinned to digests.
2. Bicep grants the API identity Azure Maps Data Reader on the named existing
   Maps account. Key Vault Secrets User, Blob Data Contributor, Service Bus
   Data Sender, and Service Bus Data Receiver assignments use separate
   least-privilege API/worker principals. Blob public networking is disabled;
   the Container Apps environment resolves Blob through the dedicated private
   endpoint and private DNS zone.
3. Bicep always creates the PostgreSQL Key Vault secret. It creates AirNow and
   NLR secrets only when Pro modules can run, and Stripe secrets only in
   `stripe` mode. NOAA climate normals use the official no-auth interface.
   Supply secure parameters from the protected deployment environment; do not
   commit them or put secret values in ordinary GitHub variables.
4. Read the generated `webHost`, `apiUrl`, and `azureMapsClientId` outputs. Set
   the PWA `VITE_API_BASE_URL`, `VITE_BILLING_MODE`, Entra/Maps values, redirect
   URI, and privacy/terms/support URLs; build for the generated HTTPS origin. A
   custom domain is optional. If `publicWebOrigin` is omitted, Bicep configures
   the API with the generated Static Web Apps origin.
5. Configure the beta External ID email/password flow, redirect/logout URI,
   `access_as_user` API scope, token audience, and required email-code MFA.
   Keep the API's versioned authority separate from the SPA authority and trust
   both the friendly CIAM host and the GUID-based issuer host. Personal
   Microsoft-account federation is deferred until separately approved. The beta
   tenant has Security Defaults disabled and the enabled
   `CSI Beta - Require MFA` Conditional Access policy applies to all users of
   only the Civil Site Intelligence Web application. Do not broaden that policy
   without separate approval.
6. Keep the initial beta at `billingMode=disabled`. Use
   `billingMode=beta_grants` only in beta after AirNow/NLR readiness and a
   separate reviewed deployment. Invited testers use the manual
   release-operations job with `grant --user-id <Entra subject> --expires-at
   <ISO-8601 UTC>`; those grants must expire within 30 days. The owner-only
   developer entitlement is instead provisioned after sign-in only when its
   enabled flag, exact email, and immutable External ID object ID are supplied
   through protected deployment configuration. It has normal Pro quotas unless
   the separately reviewed `BetaDeveloperAccess__Unlimited=true` setting is
   enabled. That setting removes only application report/project quotas for the
   configured developer; API/provider limits and Azure monitoring remain. The
   entitlement is deleted with the account and ignored outside beta
   `beta_grants`. Use
   `billingMode=disabled` for the first Store production release. Do not supply
   Stripe configuration for either release.
7. Start the one-time `db-migrate` Container Apps Job before deploying new API/worker revisions. For FHWA, either supply an already staged private `nbiImportBlobUri`, or supply the exact allowlisted official `nbiSourceZipUrl` plus `nbiStagingBlobUri`; the VNet-connected NBI job downloads only from `www.fhwa.dot.gov/bridge/nbi/`, extracts exactly one delimited file, and stages it through managed identity because Blob public access is disabled. Review the headers and composite record identity, then deliberately start the first import with `nbiApproveSchema=true`. Immediately redeploy/restore the job with approval false. Review the FDOT metadata and field contract, then run `CivilSite.FdotIngest --approve-schema` once before enabling Florida; Azure schedules later runs without approval authority for Monday 04:00 UTC.
8. Verify the declared 14-day PostgreSQL backups, access policy, restore test, and PostGIS extension. The initial template must still pass the subscription's network/security review before production.
9. Confirm the Bicep-created USD $100 monthly resource-group budget and notifications at 50%, 80%, and 100%, or deliberately deploy a different publisher-approved limit.

The beta-only release-operations job also provides two restricted validation
commands. Run them only from the VNet-connected job identity and retain their
non-sensitive JSON output with the release evidence:

```powershell
az containerapp job start --resource-group <resource-group> --name <release-ops-job> --container-name release-ops --args database-manifest
az containerapp job start --resource-group <resource-group> --name <release-ops-job> --container-name release-ops --args blob-recovery-canary
```

`database-manifest` emits aggregate counts and approved dataset/schema
checksums without user or record IDs. `blob-recovery-canary` creates, deletes,
recovers, verifies, and deletes only its own random 32-byte object using Blob
versions. It does not restore or alter user artifacts.

Report creation writes the immutable snapshot and dispatch record atomically. The API outbox dispatcher publishes to Service Bus with the report ID as the duplicate-detection key, and the worker conditionally claims each queued report before processing. When Service Bus is not configured, local development uses the same reports table through the in-process worker.

## Required configuration

| Setting | Component | Purpose |
| --- | --- | --- |
| `AZURE_SHARED_LOCATION` / `AZURE_WORKLOAD_LOCATION` | protected release workflow | Shared-resource region and VNet/PostgreSQL/Container Apps region; beta uses `eastus2` and `centralus` respectively |
| `App__ReleaseChannel` | API, worker, release operations | `beta` or `production`; prevents beta grants in production |
| `Billing__Mode` / `VITE_BILLING_MODE` | API, worker, PWA | `beta_grants` for private beta, `disabled` for first Store release, or separately approved `stripe` |
| `BetaDeveloperAccess__Enabled` / `Email` / `ObjectId` / `Unlimited` | API, worker | Optional owner-only private-beta entitlement; protected email/object ID must match signed External ID claims exactly. `Unlimited` is beta-only and removes application report/project quotas only for that developer. |
| `ConnectionStrings__Postgres` | API, worker | TLS PostgreSQL connection |
| `Authentication__Authority` / `Audience` | API | Versioned External ID authority and API client-ID audience |
| `AzureMaps__ClientId` | API | Entra-backed map token issuance |
| `VITE_AZURE_MAPS_CLIENT_ID` | PWA | Azure Maps account ID, not a secret |
| `VITE_ENTRA_CLIENT_ID` / `AUTHORITY` / `ISSUER_HOST` / `API_SCOPE` | PWA | External ID redirect, trusted CIAM issuer, and API access token |
| `VITE_PRIVACY_URL` / `TERMS_URL` / `SUPPORT_URL` | PWA | Store-reviewable legal and support destinations |
| `ServiceBus__FullyQualifiedNamespace` / `QueueName` | API, worker | Managed-identity report dispatch |
| `Storage__ServiceUri` / `Container` | API, worker | Private reports, exports, branding, and evidence artifacts |
| `PdfRenderer__BaseUrl` | API | Internal Playwright renderer origin |
| `App__PublicUrl` | API | Exact CORS origin |
| `Proxy__KnownNetwork` | API | Trusted Container Apps ingress subnet for forwarded HTTPS/client headers |
| `Stripe__SecretKey` / `WebhookSecret` / `ProPriceId` | API | Required only in a future approved `stripe` release |
| `Providers__NwsUserAgent` | API, worker | Monitored product/contact identity required by NWS |
| `Providers__AirNowApiKey` / `NrelApiKey` | API, worker | Required from Key Vault only when Pro modules are enabled. The legacy `NrelApiKey` configuration name is retained for compatibility with the current NLR Developer Network. |
| `SourceMonitoring__Enabled` / `IntervalHours` | Worker | Weekly local/NLCD/NOAA contract checks |

GitHub environment variables use `ENTRA_API_AUTHORITY` for the API and
`ENTRA_SPA_AUTHORITY` for the PWA. `ENTRA_ISSUER_HOST`, `ENTRA_AUDIENCE`,
`ENTRA_SPA_CLIENT_ID`, and `ENTRA_API_SCOPE` are also non-secret beta values.
`AZURE_TENANT_ID` remains the workforce tenant used only by GitHub-to-Azure
OIDC; do not replace it with the External ID tenant.

Production API and worker replicas never migrate the database automatically. Start the Bicep-created migration job once, wait for a successful execution, and only then deploy the new revisions. The migration and import containers are non-root and must use digest-pinned images from the protected release record.

## Observability gates

The template creates an operations workbook, alert action group, and Service
Bus backlog/dead-letter alerts. Application-log query alerts are deliberately
gated by `deploy_log_alerts`; they remain disabled in the current beta until
their Application Insights tables and KQL queries are validated. Logs must
include correlation/report/provider IDs and latency, but never upstream
payloads, access tokens, Stripe secrets, full authorization headers, or
customer logo bytes.

Before promotion, run the golden-site matrix, one-provider/total-outage tests,
beta-grant expiry/revocation tests, restore testing, account export/deletion, and
a seven-day direct-link beta soak. Stripe replay tests are required only before
a future `stripe` release.

## Launch blockers tracked in this beta

- Keep the approved FHWA/FDOT imports and protected AirNow/NLR inputs active.
  Review and deploy the owner-only unlimited beta option before the post-fix
  matrix; do not weaken the protected email/object-ID binding.
- Complete the 18-site, manual accessibility, load, failure, cross-user,
  restore, deletion, checksum-parity, source-approval, and seven-day beta soak
  evidence. Validate the gated log-query alerts. Stripe is not a blocker for
  the Free beta or first Free-only Store submission.
- The PWABuilder/MSIX package requires a stable production HTTPS origin and the approved public manifest identity: Name `Sajib-Civil-Engineer-BD.CivilSiteIntelligence`, Publisher `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13`, and PublisherDisplayName `Sajib-Civil-Engineer-BD`. The generated `*.azurestaticapps.net` hostname is acceptable; a purchased domain is optional. Store ID is `9PGHVHW7RJ1Z`. Package Family Name, Package SID, MSA app ID, certification credentials, and signing secrets must not be committed.
