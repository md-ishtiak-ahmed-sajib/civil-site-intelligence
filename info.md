# Civil Site Intelligence — build, run, test, deploy, and publish

This is the canonical operator guide for the Civil Site Intelligence Windows
PWA/MSIX product. Run commands from the repository root:

```powershell
Set-Location "D:\Project\Civil Site Intelligence"
```

The product is preliminary site screening only. It is not a survey, engineering
design, environmental due-diligence opinion, flood determination, regulatory
determination, or professional advice.

## 1. Product and Store identity

| Field | Value |
| --- | --- |
| Product name | Civil Site Intelligence |
| Developer | Md Ishtiak Ahmed Sajib |
| Publisher display name | Sajib-Civil-Engineer-BD |
| Package identity name | `Sajib-Civil-Engineer-BD.CivilSiteIntelligence` |
| Package publisher | `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13` |
| Store ID | `9PGHVHW7RJ1Z` |
| Store URL | `https://apps.microsoft.com/detail/9PGHVHW7RJ1Z` |
| Store protocol URL | `ms-windows-store://pdp/?productid=9PGHVHW7RJ1Z` |

Do not add the Package Family Name, Package SID, MSA app ID, test credentials,
or private Partner Center records to this repository.

Immediately verify the reserved name in Partner Center. Microsoft may remove an
unused reservation after three months. A reservation is not trademark clearance.

## 2. Prerequisites

Required for local work:

- Windows 10 or 11 and PowerShell 7;
- Git;
- Node.js 24 or later;
- pnpm 11 or later through Corepack;
- .NET 10 SDK matching `global.json`; and
- Microsoft Edge for PWA installation and Windows behavior.

Optional by task:

- Docker Desktop for PostgreSQL/PostGIS and container builds;
- Azure CLI/Bicep for infrastructure deployment;
- PWABuilder for Store packaging;
- Windows SDK tools for optional local package inspection/WACK preflight; and
- a local Chromium executable or the supplied container for Playwright PDF tests.

Verify the main toolchain:

```powershell
git --version
node --version
pnpm --version
dotnet --version
docker --version
```

## 3. Restore dependencies

```powershell
pnpm install --frozen-lockfile
dotnet restore CivilSiteIntelligence.slnx
dotnet tool restore
```

Do not commit `node_modules`, `bin`, `obj`, `dist`, databases, artifacts,
environment files, provider keys, Stripe secrets, or signing material.

## 4. Run locally with SQLite

SQLite, local artifact storage, development authentication, and the in-process
worker are the default development path. Start the API in terminal 1:

```powershell
Set-Location "D:\Project\Civil Site Intelligence"
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:Database__Path = "data/civil-site-local.db"
$env:Providers__NwsUserAgent = "CivilSiteIntelligence/0.2 (+mailto:ishtiaksajib.duengg@bec.edu.bd)"
dotnet run --project apps/api --launch-profile http
```

The API listens at `http://localhost:5187`. Confirm health:

```powershell
Invoke-WebRequest http://localhost:5187/health
```

Start the Vite PWA in terminal 2:

```powershell
Set-Location "D:\Project\Civil Site Intelligence"
pnpm dev
```

Open `http://localhost:5173/app`. Development requests use the isolated
`demo-user` identity unless Entra is configured. Address search and the live
Azure basemap require Azure Maps configuration; direct coordinates and the
sample locations work without it. Free reports show Pro modules as
`not_entitled` and do not call those upstream providers.

Recommended initial test:

- Houston: latitude `29.7604`, longitude `-95.3698`, radius `1` mile.
- Toronto rejection: latitude `43.6532`, longitude `-79.3832`; expect HTTP 422
  without quota use.

Stop a foreground process with `Ctrl+C`. To start with a fresh development
allowance without deleting an existing database, change `Database__Path` to a
new filename and restart the API.

## 5. Run with PostgreSQL/PostGIS

Start PostgreSQL and the API container:

```powershell
docker compose up --build
```

Then run the PWA separately:

```powershell
pnpm dev
```

The Compose configuration is for local development only. Its password must not
be reused in beta or production. For a host-run API against PostgreSQL, set a
TLS-capable production-style connection string:

```powershell
$env:ConnectionStrings__Postgres = "Host=localhost;Port=5432;Database=civilsite;Username=civilsite;Password=<local-password>"
dotnet run --project apps/api --launch-profile http
```

Remove the variable before returning to SQLite:

```powershell
Remove-Item Env:ConnectionStrings__Postgres -ErrorAction SilentlyContinue
```

## 6. Test the production PWA locally

The Vite development server does not represent the final service-worker build.
Keep the API running, then build with an explicit API origin:

```powershell
$env:VITE_API_BASE_URL = "http://localhost:5187"
pnpm --filter @civil-site/web build
pnpm --filter @civil-site/web preview --host localhost --port 5173
```

Open `http://localhost:5173/app` in Edge. Verify the manifest, service worker,
standalone display, shortcuts, report generation, PDF, user-controlled update
prompt, offline save, offline launch, and disabled new scans while offline.
Install locally from **Edge > Apps > Install Civil Site Intelligence**.

## 7. PDF renderer

If `PdfRenderer__BaseUrl` is empty, the API uses the built-in fallback PDF.
To test the isolated Playwright renderer without installing Chromium locally:

```powershell
docker build --file apps/pdf-renderer/Dockerfile --tag civil-site-pdf:local .
docker run --rm --name civil-site-pdf -p 3000:3000 civil-site-pdf:local
```

Before starting the API in another terminal:

```powershell
$env:PdfRenderer__BaseUrl = "http://localhost:3000"
```

The renderer blocks external page requests and listens on port 3000.

## 8. Deterministic verification

```powershell
pnpm lint
pnpm test
pnpm build
dotnet build CivilSiteIntelligence.slnx -c Release
dotnet test tests/CivilSite.Tests -c Release --filter "Category!=Live"
```

Regenerate and verify the frontend/backend contract:

```powershell
pnpm contracts:generate
git diff --exit-code -- apps/web/openapi.json apps/web/src/generated/api-schema.ts
```

Opt-in live tests call government services and can take up to 90 seconds:

```powershell
$env:Providers__NwsUserAgent = "CivilSiteIntelligence/0.2 (+mailto:ishtiaksajib.duengg@bec.edu.bd)"
dotnet test tests/CivilSite.Tests -c Release --filter "Category=Live"
```

A partial report is a valid outcome when at least one entitled source returns
usable data. An unavailable source must never be interpreted as no risk.

## 9. Release builds

Build browser and PDF assets:

```powershell
pnpm build
```

The PWA output is `apps/web/dist`; the compiled PDF renderer is
`apps/pdf-renderer/dist` (its production container also supplies Chromium).

Publish .NET services to ignored artifact directories:

```powershell
dotnet publish apps/api/CivilSite.Api.csproj -c Release -o artifacts/api
dotnet publish apps/worker/CivilSite.Worker.csproj -c Release -o artifacts/worker
```

These commands place the API and worker outputs in `artifacts/api` and
`artifacts/worker`. The entire `artifacts` directory is ignored by Git.

Build production container images with immutable release tags or digests:

```powershell
$releaseVersion = "0.1.0"
docker build --file apps/api/Dockerfile --tag "civil-site-api:$releaseVersion" .
docker build --file apps/worker/Dockerfile --tag "civil-site-worker:$releaseVersion" .
docker build --file apps/pdf-renderer/Dockerfile --tag "civil-site-pdf:$releaseVersion" .
```

Do not bake environment-specific URLs, provider credentials, signing keys, or
Stripe secrets into source, PWA assets, or images.

## 10. Configuration

`.env.example` is a key-name reference. The repository root `.env` is not
automatically loaded by .NET or by the Vite project under `apps/web`. Set values
through the shell, a deliberate local loader, CI environment, Container Apps
configuration, or Key Vault references.

Important production settings include:

- `ConnectionStrings__Postgres`;
- `Authentication__Authority` and `Authentication__Audience`;
- `AzureMaps__ClientId` and `VITE_AZURE_MAPS_CLIENT_ID`;
- `ServiceBus__FullyQualifiedNamespace` and `ServiceBus__QueueName`;
- `Storage__ServiceUri` and `Storage__Container`;
- `PdfRenderer__BaseUrl`;
- `Stripe__SecretKey`, `Stripe__WebhookSecret`, and `Stripe__ProPriceId`;
- `Providers__NwsUserAgent`, `Providers__AirNowApiKey`, and
  `Providers__NrelApiKey`; and
- `VITE_API_BASE_URL`, `VITE_ENTRA_*`, `VITE_PRIVACY_URL`,
  `VITE_TERMS_URL`, and `VITE_SUPPORT_URL`.

All provider and billing secrets stay server-side. Only `VITE_*` values are
compiled into the browser bundle, so they must never contain a secret.

## 11. Production Azure deployment

Before packaging for the Store:

1. Register and verify an owner-controlled HTTPS domain.
2. Create separate dev, beta, and production Azure environments.
3. Build and push immutable API, worker, and PDF image digests to ACR.
4. Deploy `infra/main.bicep` following `docs/DEPLOYMENT.md`.
5. Configure Entra External ID user flows, redirect/logout URLs, API scope, and
   audience.
6. Configure Azure Maps managed-identity access and the browser account ID.
7. Store Stripe, AirNow, NREL, and other secrets in Key Vault.
8. Verify Service Bus, Blob, PostgreSQL/PostGIS migrations, backups, restore,
   private networking, DNS/TLS, telemetry, dashboards, and alert destinations.
9. Import the current FHWA NBI/SNBI dataset and record its year/checksum.
10. Host the approved privacy, terms, and support pages and build the PWA with
    their production URLs.
11. Run the golden-site matrix and the seven-day beta/direct-link soak.

Do not deploy the Development authentication handler to a public environment.

## 12. Package with PWABuilder

1. Verify that the production PWA is online over HTTPS and that the manifest
   `id`, `start_url`, `scope`, icons, and service worker are final.
2. Submit the production URL to [PWABuilder](https://www.pwabuilder.com/), resolve
   report-card action items, then choose **Package for stores > Windows**.
3. Use the exact Name, Publisher, and PublisherDisplayName in section 1.
4. Generate the Partner Center submission artifact and retain its SHA-256 hash,
   PWABuilder options, Git commit, and test record privately.
5. Install the test package on clean supported Windows 10/11 machines. Exercise
   fresh install, launch, shortcuts, upgrade, offline behavior, update prompt,
   authentication, billing, export, and uninstall.

For a Store MSIX/PWA submission, Microsoft signs the certified package. Do not
buy or upload a production PFX for this Store-only path. Follow
`code_signing_policy.md`.

Windows App Certification Kit can be retained as an optional local preflight,
but Microsoft now marks WACK as deprecated. Partner Center preprocessing and
certification are authoritative.

## 13. Partner Center submission

1. Verify the Civil Site Intelligence name reservation and product identity.
2. Start an MSIX/PWA submission.
3. Set the Store download price to Free, initial market to United States,
   Productivity as primary category, and Business as secondary where available.
4. Upload the PWABuilder Windows package.
5. Complete properties, age rating, pricing/availability, package, listing,
   privacy information, and submission options.
6. Declare that accounts, project locations, billing identifiers, and optional
   branding are processed; supply the public privacy URL.
7. Supply an owner-controlled website/support URL or support email. Microsoft
   does not provide application support.
8. Provide at least four current screenshots: Projects, New Report, completed
   Report/Map, and Evidence/PDF. One is the technical minimum; four or more are
   recommended for a complete listing.
9. Provide certification notes and non-expiring test accounts for Free and Pro
   flows. Never commit test credentials.
10. Disclose Stripe checkout, USD $19/month Pro terms, limits, cancellation,
    online-data dependence, partial reports, offline limitations, location
    handling, and the preliminary-screening boundary.
11. Select available-but-not-discoverable/direct-link visibility or a publishing
    hold for the first release.
12. Submit for certification, correct every certification defect, complete the
    seven-day production soak, and only then enable public discoverability.

The current Store permits non-gaming apps to use an appropriate secure commerce
provider, but recheck the effective Store policy at every submission. The user
must see Stripe identified as the transaction provider and confirm the purchase.

Microsoft Store references:

- [PWA submission checklist](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/pwa/create-app-submission)
- [PWABuilder Store packaging](https://learn.microsoft.com/en-us/microsoft-edge/progressive-web-apps/how-to/microsoft-store)
- [Code-signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options)
- [Current Store policies](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)
- [PWA pricing and visibility](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/pwa/price-and-availability)
- [Name reservations](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/add-on/reserve-your-apps-name)

## 14. Updates after publication

Ordinary hosted HTML, CSS, JavaScript, API, and service changes can deploy through
the controlled web/cloud release process without a new Store package. Changes to
manifest identity, scope, start URL, icons, declared capabilities, or package
metadata require a new PWABuilder package and Partner Center submission.

Never reload an active report silently. Preserve the user-confirmed service-
worker update prompt and immutable report snapshots.

## 15. Required legal and release records

- `LICENSE` — proprietary repository source license;
- `NOTICE` — product, provider, and attribution notice;
- `THIRD_PARTY_NOTICES.md` — resolved production dependency notices;
- `Privacy.md` — canonical review-ready privacy policy;
- `code_signing_policy.md` — approved signing and release controls;
- `docs/TERMS_DRAFT.md` — terms requiring final legal approval;
- `docs/STORE_SUBMISSION_DRAFT.md` — listing and certification material; and
- `docs/IMPLEMENTATION_STATUS.md` — remaining technical and external gates.

After any dependency change, regenerate the production dependency inventory:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-ThirdPartyNotices.ps1
git diff -- THIRD_PARTY_NOTICES.md
```

The repository LICENSE is not the Store end-user EULA. Finalize and host terms
and privacy pages before representing them as production legal documents.

## 16. Common troubleshooting

- **Port already used:** stop the existing process or find it with
  `Get-NetTCPConnection -LocalPort 5173,5187,3000`.
- **NWS says not configured:** set a valid monitored `Providers__NwsUserAgent`
  before starting the API.
- **Address search/map unavailable:** configure Azure Maps or enter WGS84
  coordinates directly.
- **Pro modules are not included:** expected for a Free entitlement; configure
  Stripe test mode and signed webhooks to test Pro end-to-end.
- **Transportation unavailable:** import an official annual FHWA NBI/SNBI CSV.
- **Partial report:** inspect per-module evidence/status; partial is valid when
  at least one entitled source returns usable information.
- **Preview cannot reach API:** rebuild with `VITE_API_BASE_URL` set and confirm
  API CORS `App__PublicUrl` exactly matches the PWA origin.
- **PDF renderer fails:** use the fallback by clearing `PdfRenderer__BaseUrl`, or
  verify the renderer health endpoint and Chromium/container configuration.
- **Free allowance exhausted:** start the API with a new `Database__Path` for a
  separate development database; do not delete a database you need to retain.
