# Architecture

This document describes the architecture currently implemented in the
repository. It does not propose a replacement design.

## 1. Architecture Overview

Civil Site Intelligence is a pnpm monorepo containing a React PWA and a set of
.NET services and tools. The browser uses the versioned ASP.NET Core API for
application data and receives a short-lived Azure Maps token from it. When the
interactive map is enabled, the Azure Maps Web SDK then contacts Azure Maps
directly for basemap rendering. The API owns authentication, user-scoped
records, quotas, billing, map-token/geocoding/static-map operations, artifacts,
and exports.

Report creation is asynchronous. In production, the API writes the immutable
report and an outbox dispatch record in the same database transaction. An
outbox dispatcher publishes the report ID to Azure Service Bus, and a separate
.NET worker claims and processes the job. In Development, an in-process worker
uses the same reports table when Service Bus is not configured.

Provider adapters call the configured authoritative U.S. sources independently. Normalized module
results are saved as providers finish. Large evidence and generated files are
stored separately from the report JSON. The UI polls the report and can save a
completed snapshot and its verified artifacts in IndexedDB.

## 2. Application Flow

```mermaid
flowchart TD
    User[Individual user] --> PWA[React / Fluent UI PWA]
    PWA -->|MSAL sign-in| Entra[Microsoft Entra External ID]
    PWA -->|Bearer token or Development demo header| API[ASP.NET Core API /api/v1]

    API --> DB[(SQLite in Development\nPostgreSQL/PostGIS in production)]
    API --> Outbox[(Transactional report outbox)]
    Outbox -->|Production| Bus[Azure Service Bus]
    Bus --> Worker[.NET report worker]
    Outbox -->|Development fallback| LocalWorker[In-process API worker]

    Worker --> Providers[Approved U.S. provider adapters]
    LocalWorker --> Providers
    Providers --> DB
    Providers --> Artifacts[(Local files or non-public Blob container)]

    API --> Maps[Azure Maps search, token, and static image services]
    PWA -->|Web SDK using short-lived token| Maps
    API -.->|Only in stripe mode| Stripe[Stripe Checkout, portal, and webhooks]
    API --> PDF[Playwright / Chromium PDF renderer]
    PDF --> Artifacts

    DB --> API
    Artifacts --> API
    API --> PWA
    PWA --> IndexedDB[(Dexie / IndexedDB offline reports and artifacts)]
```

## 3. Major Components

### Web application

`apps/web` is a React 19 TypeScript PWA built with Vite. React Router supplies
the page routes, TanStack Query owns server-state fetching and mutation state,
and `openapi-fetch` uses the generated TypeScript contract. Fluent UI React v9,
Fluent icons, and repository CSS create the interface. Dexie stores selected
offline reports and evidence artifacts.

### HTTP API

`apps/api` is an ASP.NET Core 10 minimal API. It exposes `/api/v1`, validates
Entra bearer tokens in production, uses a Development-only authentication
handler locally, scopes data to the current user, enforces quotas and rate
limits, issues short-lived map tokens, proxies search/reverse geocoding, stores
static map images, coordinates billing, serves artifacts, and creates exports.

### Shared core

`src/CivilSite.Core` contains the domain records, module registry, EF Core
context/repositories, quota and report services, provider contracts/adapters,
source-contract registry, caches, evidence/artifact abstractions, exports, and
report orchestration. This is the primary application layer shared by the API,
worker, and data tools.

### Background worker

`apps/worker` processes Service Bus jobs in production and can monitor pinned
source contracts. It uses the same domain, provider, persistence, and artifact
code as the API. Jobs are conditionally claimed so duplicate deliveries do not
process an already completed report again.

### PDF renderer

`apps/pdf-renderer` is an Express service that uses Playwright Core and Chromium
to render the API's print HTML as a U.S. Letter PDF. The production validator
requires this service. The API validates returned PDF content; when no renderer
is configured in the supported local-development path, it creates a reduced
text-only PDF without the logo, map, or evidence images.

### Data and contract tools

The `tools` projects provide one-time EF migrations, OpenAPI export, official
FHWA NBI/SNBI ingestion, schema-checked FDOT ingestion, source-contract
operations, and restricted expiring entitlement grants for the private beta.
Static imports retain dataset versions, original fields, and checksums.

## 4. File and Folder Structure

```text
Civil Site Intelligence/
├── apps/
│   ├── api/                  ASP.NET Core API and local worker
│   ├── web/                  React/Vite PWA
│   ├── worker/               Production background worker
│   └── pdf-renderer/         Playwright PDF service
├── src/
│   └── CivilSite.Core/       Domain, providers, persistence, billing, exports
├── tools/
│   ├── CivilSite.ContractExporter/
│   ├── CivilSite.DbMigrate/
│   ├── CivilSite.FdotIngest/
│   ├── CivilSite.NbiIngest/
│   ├── CivilSite.ReleaseOps/
│   └── CivilSite.SourceContracts/
├── tests/
│   ├── CivilSite.Tests/      .NET deterministic and opt-in live tests
│   └── e2e/                  Playwright browser tests
├── infra/                    Azure Bicep templates
├── docs/                     Deployment, quality, source, legal, Store runbooks
├── scripts/                  Repository maintenance scripts
├── package.json              pnpm workspace scripts
└── CivilSiteIntelligence.slnx
```

`Not-connected-to-project` is excluded discovery material. It is not part of
the application architecture, package, or provider-licensing authority.

## 5. Tech Stack

### Frontend

- React 19 and React DOM
- TypeScript 6 in bundler mode with unused-value, module, and fall-through
  compiler checks
- Vite 8 and `vite-plugin-pwa`
- React Router 7
- `openapi-fetch` with generated `openapi-typescript` types
- Azure Maps Web SDK 3

### Backend

- .NET 10 and ASP.NET Core minimal APIs
- .NET `BackgroundService` workers
- Built-in dependency injection, health checks, rate limiting, Problem Details,
  authentication, and authorization
- Resilient typed `HttpClient` instances for provider adapters

### Database and storage

- EF Core 10
- SQLite and local file artifacts for Development
- PostgreSQL 17 with PostGIS/NetTopologySuite in production
- A non-public Azure Blob container, accessed through managed identity and
  owner-scoped keys, for large evidence, maps, reports, exports, and branding.
  Bicep disables public Storage networking and connects the Container Apps VNet
  through a dedicated Blob private endpoint and private DNS zone.
- Dexie/IndexedDB for user-selected offline browser copies

### Authentication and billing

- Microsoft Entra External ID through MSAL Browser in the PWA
- JWT bearer validation in the API
- Development-only demo authentication and Local Pro entitlement
- `CommercePolicy` with explicit `disabled`, `beta_grants`, and `stripe` modes;
  private-beta invited grants expire, while the optional owner-only developer
  entitlement is bound to matching configured/signed External ID email and
  object ID. Neither can authorize a production release
- Stripe .NET SDK for dormant Checkout, portal, subscription validation, and
  signed webhook processing that is callable only in `stripe` mode

### Styling and state management

- Fluent UI React v9 and Fluent 2-generated light/dark themes
- Fluent UI icon package
- Segoe UI Variable with Segoe UI/system fallbacks
- Repository CSS for layout, responsive behavior, status treatments, and maps
- TanStack Query for remote server state
- React component state for view-local interactions

### Build and contracts

- pnpm 11 workspace with a locked dependency graph
- .NET SDK 10.0.400 with warnings treated as errors
- OpenAPI snapshot exported from the API and generated into TypeScript
- Dockerfiles for API, worker, PDF, migration, import, and release-operations jobs

### Testing and security checks

- xUnit and ASP.NET Core test host for .NET tests
- Vitest and Testing Library for frontend unit tests
- Playwright and axe-core for browser/accessibility automation
- EF pending-model and disposable PostGIS migration checks
- GitHub Actions for builds, live contracts, CodeQL, dependency review, secret
  scanning, container scanning, SBOMs, and Bicep compilation

### Deployment

- Azure Static Web Apps for the hosted PWA. Its generated
  `*.azurestaticapps.net` HTTPS hostname is the default production origin; a
  purchased custom domain is optional.
- Azure Container Apps for API, worker, PDF renderer, migration, import, and a
  manual beta-only release-operations job for invited grants and restricted
  database/Blob recovery validation.
  External API ingress uses the generated `*.azurecontainerapps.io` hostname
  unless an optional custom domain is deliberately configured.
- Azure Database for PostgreSQL/PostGIS, Service Bus, Blob Storage, Key Vault,
  Application Insights/OpenTelemetry, and Azure Container Registry
- PWABuilder-generated MSIX for the Microsoft Store after production validation

## 6. Configuration Boundary

The root [`.env.example`](../../.env.example) is a key-name reference and is not
loaded automatically by Vite or .NET. The PWA receives only public build-time
values such as `VITE_API_BASE_URL`, `VITE_BILLING_MODE`, Azure Maps/Entra client,
SPA authority, issuer-host, and scope settings, and hosted privacy, terms, and
support URLs. `VITE_*` values must never contain secrets.

ASP.NET Core uses normal hierarchical configuration, including
`ConnectionStrings__Postgres`, `Database__Path`, `Worker__RunInApi`,
`App__ReleaseChannel`, `Billing__Mode`, `BetaDeveloperAccess__Enabled`,
`BetaDeveloperAccess__Email`, `BetaDeveloperAccess__ObjectId`,
`Authentication__Authority`, `Authentication__Audience`, `AzureMaps__ClientId`,
`ServiceBus__FullyQualifiedNamespace`, `Storage__ServiceUri`,
`PdfRenderer__BaseUrl`, `Stripe__*`, `Providers__*`, and
`APPLICATIONINSIGHTS_CONNECTION_STRING`. Production startup validators require
the applicable settings, reject `beta_grants` outside the beta channel, validate
the configured developer identity when enabled, and require Stripe or
AirNow/NLR secrets only for modes that can invoke them.
Provider and Stripe secret values belong in Key Vault-backed workload
configuration.

Authenticated `/api/v1` routes also require the delegated
`access_as_user` scope. The API validates tokens against the versioned External
ID authority and API client-ID audience; the PWA uses the friendly CIAM SPA
authority and allowlists both that authority host and the GUID issuer host
returned by discovery metadata.

The Bicep `publicWebOrigin` parameter is optional. When omitted, the template
sets `App__PublicUrl` from the Static Web Apps `defaultHostname`, which removes
the need for a separately purchased domain while preserving exact-origin CORS.

## 7. Data Flow

### Fetch and display

Page components call functions in `apps/web/src/api.ts`. The OpenAPI client adds
an Entra bearer token, or the Development-only demo header, to API requests.
TanStack Query caches responses by stable query keys and invalidates related
queries after mutations. The report page polls every 1.5 seconds while a report
is queued or running.

### Create and process

1. The API validates input and resolves U.S. Census geography.
2. Quota and project ownership are checked.
3. The repository atomically creates the report snapshot and dispatch record.
4. The production outbox dispatcher sends the report ID to Service Bus; the
   Development worker claims it locally when the queue is absent.
5. `ReportProcessor` runs at most six providers concurrently within an
   85-second report budget.
6. Results and evidence are normalized and saved after each provider finishes.
7. Pending evidence files are checksummed and stored through `IArtifactStore`.
8. The report fails when no module is `available`. With at least one available
   module, it is partial only when another module is `failed` or
   `temporarily_unavailable`; otherwise it is complete. `no_data`,
   `outside_coverage`, and `not_entitled` remain visible module states.

### Cache and imported data

Provider-result and raw-response caches retain source provenance and expiration.
Live failures can show checksum-traceable stale evidence while remaining
`temporarily_unavailable`. Versioned NBI/SNBI and FDOT records are imported into
the database through deliberate schema approval instead of browser or live
provider calls.

### Offline storage

Only a completed or partial report can be saved offline. The PWA requires and
checksum-verifies every referenced evidence artifact. It also attempts to save
the checksum-verified report basemap, but map capture is optional so local
development can fall back to a coordinate illustration. Offline reads use the
historical report JSON and stored artifacts and do not call report-generation
APIs. The static basemap does not reproduce the interactive radius or source
layers.

## 8. Routing / Navigation

| Browser route | Page |
| --- | --- |
| `/` | Redirects to `/app/projects` |
| `/privacy` | Public privacy policy compiled from `docs/legal/privacy-policy.md` |
| `/terms` | Public terms compiled from `docs/legal/terms-of-use-draft.md` |
| `/support` | Public support information compiled from `docs/legal/support.md` |
| `/account-data` | Public export and deletion guidance compiled from `docs/legal/account-data.md` |
| `/app` | Redirects to `/app/projects` |
| `/app/projects` | Projects and recent reports |
| `/app/new` | Address/coordinate/map input and report creation |
| `/app/report/:id` | Report overview, modules, map, evidence, retry, refresh, and PDF |
| `/app/sources` | Module catalog and provider readiness |
| `/app/exports` | Report and offline-copy export workspace |
| `/app/account` | Plan, billing, branding, export, and account deletion |

The four public routes render outside `AuthGate`. Application and account-data
operations under `/app` remain authenticated. Unknown routes redirect to
Projects. Application route modules are lazy loaded inside the shared shell.

Major API families are listed below. User-facing operations require Entra or
Development authentication. Billing and webhook routes return an unavailable
response unless `Billing__Mode=stripe`; in Stripe mode the webhook is
authenticated by its Stripe signature instead.

- `/api/v1/projects`
- `/api/v1/reports` and report refresh/module/artifact/map/PDF/export operations
- `/api/v1/usage` and `/api/v1/offline-copies`
- `/api/v1/account` and account branding/export/deletion operations
- `/api/v1/billing`
- `/api/v1/providers` and `/api/v1/providers/readiness`
- `/api/v1/maps`
- `/api/v1/webhooks/stripe` for signed Stripe events

## 9. Authentication and Authorization

The PWA initializes MSAL when Entra client, authority, and API scope settings are
present. It caches the current account in session storage and silently obtains
an API access token before redirecting for interaction when required.

The API validates the configured Entra authority and audience. All normal API
routes require authorization, and repositories receive the current user ID for
owner-scoped queries. Effective Free/Pro access is a separate authorization
boundary checked before provider calls, exports, and branding. The decision
combines the configured commerce mode with the entitlement source, expiry, and
release channel. The API provisions the owner-only `beta_developer` record
idempotently only when signed `email`, `oid`, audience, issuer, and
`access_as_user` scope checks pass. It stores the immutable object ID with the
entitlement; production, `disabled`, and `stripe` modes ignore the record. Thus
an expired beta grant, mismatched developer identity, development record, or
Stripe record from another mode cannot leak Pro access across release channels.

When the ASP.NET environment is Development and Entra is absent, the API uses a
development authentication handler. The Vite development build sends
`X-User-Id: demo-user`; a local preview must explicitly enable demo auth. A
normal production build and production API fail when secure authentication is
missing.

## 10. External Integrations

- **Entra External ID:** user sign-in and API access tokens.
- **Azure Maps:** U.S. location search/reverse lookup, browser maps, feature
  layers, and snapshot maps.
- **Stripe:** implemented optional subscription checkout, portal, and
  entitlement events. It is inactive in the private beta and first Free-only
  Store release, and requires a separately approved `stripe` deployment mode.
- **U.S. providers:** FEMA, Census, NOAA/NWS, USDA NRCS, USGS, EPA, NLR, USFWS,
  FHWA, and allowlisted state/local publishers defined by the module and source
  contract registries. Repository allowlisting does not replace release-time
  source/legal approval.
- **Azure platform:** production database, queue, artifacts, containers,
  secrets, deployment registry, hosting, metrics, logs, and alerts.

Government providers are not included in application readiness health checks;
their failures produce honest module status instead of taking down the API.

## 11. Architectural Decisions

- `ModuleCatalog.cs` is the versioned authority for module names, order, plans,
  coverage, and disclaimers.
- `Models.cs` defines normalized report, observation, evidence, artifact,
  entitlement, and provider contracts.
- Reports are immutable source snapshots. Refresh creates a new report.
- Provider adapters return normalized results and never expose upstream keys to
  the browser.
- Missing data, out-of-coverage data, unavailable sources, entitlement limits,
  and processing failures are separate states.
- A report is useful when at least one entitled provider returns usable data;
  provider failures do not discard successful modules.
- Production dispatch uses a transactional outbox plus idempotent worker claims.
- API changes remain versioned/backward compatible and regenerate the frontend
  OpenAPI contract.
- SQLite/`EnsureCreated` is a Development convenience. Production uses reviewed
  EF migrations and PostgreSQL/PostGIS.
- Large artifacts are stored privately and owner-scoped; client and server
  verify their checksums.
- Production configuration, authentication, and secret handling fail closed.
- Azure-generated HTTPS origins are the default deployment identity; custom
  domains remain an optional presentation choice rather than a release
  dependency.
- Local source schemas are pinned and require deliberate approval when changed.

## Related Documentation

- [Documentation Index](../README.md)
- [Product Requirements](../product/requirements.md)
- [Development Rules](development-rules.md)
- [Development Phases](../product/development-phases.md)
- [Design System](design-system.md)
- [Implementation Status](../release/implementation-status.md)
- [AI Agent Instructions](../../AGENTS.md)
- [Product Feature Guide](../product/features.md)
