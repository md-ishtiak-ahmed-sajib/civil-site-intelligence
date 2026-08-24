# Deployment runbook

Use this runbook with the [local development guide](../engineering/local-development.md),
[privacy policy source](../legal/privacy-policy.md), and
[code-signing policy](../release/code-signing-policy.md).

## Environment inventory

Create separate `dev`, `beta`, and `prod` resource groups. Use East US 2 unless a required service is unavailable. Create the default monthly budget, bootstrap a Basic Azure Container Registry, build and push immutable image digests, and then deploy the application template. The publisher can deliberately override `monthlyBudgetUsd` before deployment.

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
  --parameters environmentName=beta apiImage=<registry/api@sha256:...> workerImage=<registry/worker@sha256:...> pdfRendererImage=<registry/pdf-renderer@sha256:...> migrationImage=<registry/db-migrate@sha256:...> fdotIngestImage=<registry/fdot-ingest@sha256:...> nbiIngestImage=<registry/nbi-ingest@sha256:...> nbiImportBlobUri=<private-https-blob-url> nbiDatasetYear=<YYYY> containerRegistryName=<acr-name> postgresAdminLogin=<admin> postgresAdminPassword=<secret> entraAuthority=<authority> entraAudience=<audience> azureMapsClientId=<maps-client-id> stripeSecretKey=<secret> stripeWebhookSecret=<secret> stripeProPriceId=<price-id> airNowApiKey=<secret> nrelApiKey=<secret> alertEmail=<monitored-email> nwsUserAgent="CivilSiteIntelligence/1.0 (+https://<generated-web-host>/support)"
```

The template provisions the service boundary. Complete these controlled post-deployment actions:

1. Bicep grants AcrPull to separate API, worker, PDF, and scheduled-import workloads. Keep image references pinned to digests.
2. Grant the API identity Azure Maps Data Reader on the existing Maps account. Key Vault Secrets User, Blob Data Contributor, Service Bus Data Sender, and Service Bus Data Receiver assignments are declared in Bicep with separate least-privilege API/worker principals. Blob public networking is disabled; the Container Apps environment resolves the Blob endpoint through the dedicated private endpoint and Azure-environment-specific private DNS zone.
3. Bicep creates Key Vault versions for PostgreSQL, Stripe, AirNow, and NREL secrets and exposes only secret references to Container Apps. NOAA climate normals use the official no-auth interface; there is no NCEI API-key secret. Supply secure parameters from the deployment secret store; do not commit parameter values or place secrets in ordinary GitHub variables.
4. Read the generated `webHost` and `apiUrl` deployment outputs. Set the PWA `VITE_API_BASE_URL`, `VITE_ENTRA_CLIENT_ID`, `VITE_ENTRA_AUTHORITY`, `VITE_ENTRA_API_SCOPE`, redirect URI, and public privacy/terms/support URLs; build the PWA for the stable Azure-provided HTTPS origin. A custom domain is optional. If `publicWebOrigin` is omitted, Bicep configures the API with the generated Static Web Apps origin.
5. Configure Entra External ID email and Microsoft identity flows, redirect URIs, logout URI, API scope, and token audience.
6. Configure Stripe Checkout at USD 19/month and point the signed webhook at `/api/v1/webhooks/stripe`. Replay representative subscription events before launch.
7. Start the one-time `db-migrate` Container Apps Job before deploying new API/worker revisions. Stage the approved FHWA file only from a VNet-connected, managed-identity workload because the Blob public endpoint is disabled. Then review the FHWA headers and deliberately deploy/start the one-time NBI job with `nbiApproveSchema=true`; it reads that private Blob object and records its year and SHA-256. Never leave approval enabled for a later dataset change. Review the FDOT metadata and field contract, then run `CivilSite.FdotIngest --approve-schema` once before enabling Florida; Azure schedules later runs without approval authority for Monday 04:00 UTC.
8. Verify the declared 14-day PostgreSQL backups, access policy, restore test, and PostGIS extension. The initial template must still pass the subscription's network/security review before production.
9. Confirm the Bicep-created USD $100 monthly resource-group budget and notifications at 50%, 80%, and 100%, or deliberately deploy a different publisher-approved limit.

Report creation writes the immutable snapshot and dispatch record atomically. The API outbox dispatcher publishes to Service Bus with the report ID as the duplicate-detection key, and the worker conditionally claims each queued report before processing. When Service Bus is not configured, local development uses the same reports table through the in-process worker.

## Required configuration

| Setting | Component | Purpose |
| --- | --- | --- |
| `ConnectionStrings__Postgres` | API, worker | TLS PostgreSQL connection |
| `Authentication__Authority` / `Audience` | API | Entra token validation |
| `AzureMaps__ClientId` | API | Entra-backed map token issuance |
| `VITE_AZURE_MAPS_CLIENT_ID` | PWA | Azure Maps account ID, not a secret |
| `VITE_ENTRA_CLIENT_ID` / `AUTHORITY` / `API_SCOPE` | PWA | External ID redirect and API access token |
| `VITE_PRIVACY_URL` / `TERMS_URL` / `SUPPORT_URL` | PWA | Store-reviewable legal and support destinations |
| `ServiceBus__FullyQualifiedNamespace` / `QueueName` | API, worker | Managed-identity report dispatch |
| `Storage__ServiceUri` / `Container` | API, worker | Private reports, exports, branding, and evidence artifacts |
| `PdfRenderer__BaseUrl` | API | Internal Playwright renderer origin |
| `App__PublicUrl` | API | Exact CORS origin |
| `Proxy__KnownNetwork` | API | Trusted Container Apps ingress subnet for forwarded HTTPS/client headers |
| `Stripe__SecretKey` / `WebhookSecret` / `ProPriceId` | API | Billing and entitlements |
| `Providers__NwsUserAgent` | API, worker | Monitored product/contact identity required by NWS |
| `Providers__AirNowApiKey` / `NrelApiKey` | API, worker | Pro provider credentials from Key Vault |
| `SourceMonitoring__Enabled` / `IntervalHours` | Worker | Weekly local/NLCD/NOAA contract checks |

Production API and worker replicas never migrate the database automatically. Start the Bicep-created migration job once, wait for a successful execution, and only then deploy the new revisions. The migration and import containers are non-root and must use digest-pinned images from the protected release record.

## Observability gates

The template creates an operations workbook, alert action group, application/source/workflow rules, and Service Bus backlog/dead-letter alerts. During the disposable deployment, validate workbook views for report/provider/PDF outcomes and release-gate traces, then add any subscription-specific queue-age, billing, or authentication views required by the operations reviewer. Logs must include correlation/report/provider IDs and latency, but never upstream payloads, access tokens, Stripe secrets, full authorization headers, or customer logo bytes.

Before promotion, run the golden-site matrix, one-provider/total-outage tests, billing replay tests, restore testing, account export/deletion, and a seven-day direct-link beta soak.

## Launch blockers tracked in this beta

- Deploy the locally and CI-compiled Bicep template to a disposable Azure environment before beta promotion; local compilation does not validate subscription policy, resource-provider registration, RBAC propagation, or quota.
- Complete production Entra user-flow configuration, Stripe products/webhooks, Key Vault secret references, DNS, provider contract probes, and the seven-day direct-link soak.
- The PWABuilder/MSIX package requires a stable production HTTPS origin and the approved public manifest identity: Name `Sajib-Civil-Engineer-BD.CivilSiteIntelligence`, Publisher `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13`, and PublisherDisplayName `Sajib-Civil-Engineer-BD`. The generated `*.azurestaticapps.net` hostname is acceptable; a purchased domain is optional. Store ID is `9PGHVHW7RJ1Z`. Package Family Name, Package SID, MSA app ID, certification credentials, and signing secrets must not be committed.
