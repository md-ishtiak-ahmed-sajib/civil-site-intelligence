# Deployment runbook

Use this runbook with the root [operator guide](../info.md), [privacy policy source](../Privacy.md), and [code-signing policy](../code_signing_policy.md).

## Environment inventory

Create separate `dev`, `beta`, and `prod` resource groups. Deploy `infra/main.bicep` with unique lowercase `appName`, immutable container image digests, Entra authority/audience, Azure Maps account client ID, and a generated PostgreSQL administrator password.

```powershell
az deployment group create `
  --resource-group <resource-group> `
  --template-file infra/main.bicep `
  --parameters environmentName=beta publicWebOrigin=https://<stable-pwa-domain> apiImage=<registry/api@sha256:...> workerImage=<registry/worker@sha256:...> pdfRendererImage=<registry/pdf-renderer@sha256:...> containerRegistryName=<acr-name> postgresAdminLogin=<admin> postgresAdminPassword=<secret> entraAuthority=<authority> entraAudience=<audience> azureMapsClientId=<maps-client-id> stripeSecretKey=<secret> stripeWebhookSecret=<secret> stripeProPriceId=<price-id> airNowApiKey=<secret> nrelApiKey=<secret> nwsUserAgent="CivilSiteIntelligence/1.0 (+https://<stable-pwa-domain>/support)"
```

The template provisions the service boundary. Complete these controlled post-deployment actions:

1. When `containerRegistryName` is supplied, Bicep grants AcrPull to separate API, worker, and PDF user-assigned identities before the Container Apps start.
2. Grant the API identity Azure Maps Data Reader on the existing Maps account. Key Vault Secrets User, Blob Data Contributor, Service Bus Data Sender, and Service Bus Data Receiver assignments are declared in Bicep with separate least-privilege API/worker principals.
3. Bicep creates Key Vault versions for Stripe, NCEI, AirNow, and NREL secrets and exposes only secret references to Container Apps. Supply secure parameters from the deployment secret store; do not commit parameter values or place secrets in ordinary GitHub variables.
4. Set the API public origin and the PWA `VITE_API_BASE_URL`, `VITE_ENTRA_CLIENT_ID`, `VITE_ENTRA_AUTHORITY`, `VITE_ENTRA_API_SCOPE`, redirect URI, and public privacy/terms/support URLs; build the PWA for the stable HTTPS production domain.
5. Configure Entra External ID email and Microsoft identity flows, redirect URIs, logout URI, API scope, and token audience.
6. Configure Stripe Checkout at USD 19/month and point the signed webhook at `/api/v1/webhooks/stripe`. Replay representative subscription events before launch.
7. Import the current FHWA NBI/SNBI annual dataset and record its year/checksum.
8. Apply PostgreSQL backups, firewall/private-network policy, retention, restore test, and PostGIS verification.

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
| `Storage__ServiceUri` / `Container` | API | Private report exports and company logos |
| `PdfRenderer__BaseUrl` | API | Internal Playwright renderer origin |
| `App__PublicUrl` | API | Exact CORS origin |
| `Stripe__SecretKey` / `WebhookSecret` / `ProPriceId` | API | Billing and entitlements |
| `Providers__NwsUserAgent` | API, worker | Monitored product/contact identity required by NWS |
| `Providers__AirNowApiKey` / `NrelApiKey` | API, worker | Pro provider credentials from Key Vault |

## Observability gates

Alert on report failure ratio, per-provider schema/parse failures, p95 completion over 90 seconds, jobs remaining queued over five minutes, PDF failures, Stripe signature failures, and worker restart loops. Logs must include correlation/report/provider IDs and latency, but never upstream payloads, access tokens, Stripe secrets, full authorization headers, or customer logo bytes.

Before promotion, run the golden-site matrix, one-provider/total-outage tests, billing replay tests, restore testing, account export/deletion, and a seven-day direct-link beta soak.

## Launch blockers tracked in this beta

- Deploy the locally and CI-compiled Bicep template to a disposable Azure environment before beta promotion; local compilation does not validate subscription policy, resource-provider registration, RBAC propagation, or quota.
- Complete production Entra user-flow configuration, Stripe products/webhooks, Key Vault secret references, DNS, provider contract probes, and the seven-day direct-link soak.
- The PWABuilder/MSIX package requires the stable production domain and the approved public manifest identity: Name `Sajib-Civil-Engineer-BD.CivilSiteIntelligence`, Publisher `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13`, and PublisherDisplayName `Sajib-Civil-Engineer-BD`. Store ID is `9PGHVHW7RJ1Z`. Package Family Name, Package SID, MSA app ID, certification credentials, and signing secrets must not be committed.
