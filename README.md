# Civil Site Intelligence

Civil Site Intelligence is a U.S.-first preliminary site-screening PWA for civil consultants. It accepts a point and screening radius, orchestrates independent public-data providers, preserves source evidence, and produces an interactive snapshot plus PDF, CSV, and GeoJSON exports. It is designed to be packaged for the Microsoft Store as an MSIX with PWABuilder.

> Preliminary screening only. The product is not a survey, engineering design, environmental due-diligence opinion, flood determination, code-compliance determination, or professional advice. A missing or unavailable source is never represented as no risk.

## What is implemented

- Responsive React 19/TypeScript PWA using Fluent UI v9, Fluent 2 tokens, light/dark/high-contrast themes, keyboard-visible focus, install manifest, shortcuts, offline app shell, selected-report IndexedDB storage, a user-controlled update prompt, and tenant-configured MSAL/Entra sign-in.
- Map workspace prepared for Azure Maps Web SDK v3 using short-lived Entra-backed tokens. The development fallback works without exposing a map key.
- ASP.NET Core 10 API, .NET worker, and isolated Playwright/Chromium PDF renderer, with SQLite/file development storage or PostgreSQL/PostGIS and a non-public, owner-scoped Blob container in production.
- Immutable report snapshots, independent module states, partial-result persistence, a transactional database outbox feeding Azure Service Bus, idempotent worker claims, quota credit only after usable provider data, and deterministic source-specific attention flags.
- Live core adapters for FEMA NFHL, USDA NRCS Soil Data Access, USGS EPQS/3DEP, USGS Water Data/NHD, EPA ECHO, and normalized local FHWA NBI/SNBI ingestion.
- U.S.-only enrichment adapters for Census jurisdiction, NWS conditions, NOAA NCEI climate normals, USGS earthquake catalogs, EPA AirNow, NREL PVWatts solar resource, USFWS NWI wetlands, and MRLC/NLCD land-cover context. The Census resolver rejects foreign coordinates before quota or job creation, and AirNow records are filtered to U.S. state/territory codes.
- A shared 15-module registry drives OpenAPI metadata and grouped Core/Context/Local report navigation. Pro providers are short-circuited to `not_entitled` before any upstream call.
- Official local-pack framework driven by a versioned U.S. source registry: NYC/Chicago Socrata, pinned DC layers, TxDOT, California zoning/general-plan and Caltrans traffic, weekly imported FDOT roadway/AADT plus live stations, and clearly labeled Data.gov discovery links. Zoning/land-use uses point lookup; nearby records use the selected radius, report totals, and truncate at 100.
- PostgreSQL-backed module/raw-response caching, source-version/schema monitoring, production EF Core migrations, full-geometry GeoJSON, temporal/source-record fields, non-public NLCD evidence artifacts, enriched offline snapshots, and Azure Maps feature layers.
- Branded Playwright PDF, printable HTML, CSV, and GeoJSON generation with tenant-isolated artifact retention. A fail-closed commerce policy supports Development-only Local Pro, expiring private-beta grants, an owner-only Beta Developer Pro entitlement bound to signed External ID claims, a Free-only release mode, and dormant Stripe Checkout/portal/webhook capability for a later legally supported launch.
- Account JSON export and cloud/local deletion flows.
- Generated OpenAPI TypeScript contract and contract-aware frontend requests.
- Bicep for Azure Static Web Apps, Container Apps, PostgreSQL, Blob Storage, Service Bus, Key Vault, and Application Insights resources.

## Repository map

| Path | Purpose |
| --- | --- |
| `apps/web` | Vite/React PWA |
| `apps/api` | Versioned HTTP API and development queue worker |
| `apps/worker` | Production report-processing worker |
| `apps/pdf-renderer` | Isolated Playwright/Chromium Letter-PDF service |
| `src/CivilSite.Core` | Domain model, persistence, providers, billing, exports, and orchestration |
| `tools/CivilSite.NbiIngest` | Version-aware FHWA CSV ingestion |
| `tools/CivilSite.FdotIngest` | Weekly, schema-checked FDOT RCI ingestion |
| `tools/CivilSite.DbMigrate` | One-time production EF migration job |
| `tools/CivilSite.ReleaseOps` | Restricted private-beta entitlement grant/revoke job |
| `tools/CivilSite.ContractExporter` | Reproducible OpenAPI snapshot exporter |
| `tests/CivilSite.Tests` | Unit, integration, export, and opt-in live-provider tests |
| `infra` | Azure Bicep deployment |
| `docs` | Indexed product, engineering, operations, quality, release, and legal documentation |
| `scripts` | Reproducible maintenance scripts, including third-party notices |

```mermaid
flowchart LR
  PWA["React PWA / Store MSIX"] --> API["ASP.NET Core API"]
  PWA -->|"MSAL sign-in"| ENTRA["Entra External ID"]
  PWA -->|"Web SDK with API-issued token"| MAPS["Azure Maps"]
  API -->|"search · reverse · token · static map"| MAPS
  API --> PG[("PostgreSQL + PostGIS")]
  API --> OUTBOX[("Transactional outbox")]
  OUTBOX --> BUS["Service Bus"]
  BUS --> WORKER[".NET worker"]
  API --> BLOB[("Non-public Blob container")]
  API --> PDF["Playwright PDF renderer"]
  WORKER --> GOV["Census · FEMA · NOAA/NWS · USDA · USGS · EPA · NREL · USFWS"]
  WORKER --> NBI[("Normalized NBI/SNBI")]
  API -.->|"only in stripe mode"| STRIPE["Stripe"]
```

## Project documentation

Start with the [documentation index](docs/README.md), which identifies the
source of truth for each subject.

- [Product requirements](docs/product/requirements.md)
- [Product feature guide](docs/product/features.md)
- [Development phases](docs/product/development-phases.md)
- [Architecture](docs/engineering/architecture.md)
- [Design system](docs/engineering/design-system.md)
- [Development rules](docs/engineering/development-rules.md)
- [Local build, run, and test guide](docs/engineering/local-development.md)
- [Deployment runbook](docs/operations/deployment.md)
- [Security and privacy engineering](docs/operations/security-privacy.md)
- [U.S. source-contract register](docs/operations/source-contracts.md)
- [Golden-site release matrix](docs/quality/golden-site-matrix.md)
- [Professional interpretation review](docs/quality/professional-review.md)
- [Implementation status](docs/release/implementation-status.md)
- [Owner release checklist](docs/release/owner-release-checklist.md)
- [Microsoft Store release guide](docs/release/microsoft-store-release.md)
- [Store submission draft](docs/release/store-submission-draft.md)
- [Code-signing policy](docs/release/code-signing-policy.md)
- [Review-ready privacy policy](docs/legal/privacy-policy.md)
- [Terms draft](docs/legal/terms-of-use-draft.md)
- [Support page source](docs/legal/support.md)
- [Account data controls](docs/legal/account-data.md)

### Root legal and distribution files

- [Proprietary source license](LICENSE)
- [Product and data-source notice](NOTICE)
- [Production dependency notices](THIRD_PARTY_NOTICES.md)

The legal documents remain review-ready drafts until their publication fields,
retention periods, production URLs, and qualified legal review are complete.

## Local development

Prerequisites: Node.js 24, pnpm 11.21.0 (declared by `packageManager`), and the
.NET 10.0.400 SDK selected by `global.json`.

```powershell
pnpm install --frozen-lockfile
dotnet restore CivilSiteIntelligence.slnx
dotnet run --project apps/api --launch-profile http
pnpm dev
```

Open `http://localhost:5173/app`. In Development, `X-User-Id` supplies an isolated demo identity. The default `demo-user` receives a clearly labeled Local Pro test entitlement so every Pro adapter can be tested. Deployed releases reject development entitlements and require an explicit commerce mode: `beta_grants` for expiring invited access or the configured owner-only Beta Developer entitlement, `disabled` for the first Free-only Store release, or `stripe` only when Stripe is legally and operationally available. The owner entitlement additionally requires the beta release channel and exact signed External ID email/object-ID claims. Production requires a configured Entra authority and audience; the development handler must not be used for a deployed environment.

SQLite is used by default. To exercise PostgreSQL locally:

```powershell
docker compose up --build
pnpm dev
```

`.env.example` is a configuration-key reference; the root file is not loaded automatically by Vite or .NET. Set variables in the current shell, component-specific local files, .NET user secrets, or the deployment secret store. No government-provider secret is sent to the browser.

## Verification

```powershell
pnpm lint
pnpm test
pnpm build
dotnet build CivilSiteIntelligence.slnx
dotnet test tests/CivilSite.Tests --filter "Category!=Live"
pnpm contracts:generate
git diff --exit-code -- apps/web/openapi.json apps/web/src/generated/api-schema.ts
```

The opt-in live contract test calls public upstream services and allows honest partial completion:

```powershell
dotnet test tests/CivilSite.Tests --filter "Category=Live"
```

## FHWA ingestion

Download an official annual NBI/SNBI CSV, retain its license/provenance alongside the artifact, and run:

```powershell
dotnet run --project tools/CivilSite.NbiIngest -- --file C:\data\fhwa.csv --year 2026 --connection "<PostgreSQL connection string>"
```

The importer accepts legacy and transitional aliases, converts legacy packed coordinates, preserves every original row field as JSON, and replaces only the selected dataset year.

## Release boundary

Hosted code can be deployed without a Store resubmission. Changes to manifest identity, scope, start URL, icons, capabilities, or package metadata require a new PWABuilder/MSIX submission. Follow the [local development guide](docs/engineering/local-development.md), [deployment runbook](docs/operations/deployment.md), and [Store release guide](docs/release/microsoft-store-release.md) before exposing the listing publicly.

This repository is a release-candidate foundation, not a submitted Store package. A disposable Free-only Azure beta is currently deployed with billing disabled; it is not production. Repository support for owner-only Beta Developer Pro is not live until the reviewed `beta_grants` deployment, migration, protected owner object ID, and AirNow/NREL keys are complete. The Bicep templates wire user-assigned identities to Key Vault, Blob, Service Bus, Azure Maps, and optional ACR pull access. Stripe code remains dormant until a future legally supported release is separately approved. Complete the open items in [implementation status](docs/release/implementation-status.md), import and approve current static datasets, run the golden-site/beta soak gates, configure a separately approved production environment, and package against the reserved Partner Center product identity. A separately purchased custom domain is optional. Review and complete the [Store submission copy](docs/release/store-submission-draft.md), [canonical privacy policy](docs/legal/privacy-policy.md), and [terms draft](docs/legal/terms-of-use-draft.md) with qualified counsel before publishing them.
