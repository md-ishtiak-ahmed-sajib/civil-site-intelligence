# Project Development Rules

These rules help developers and AI coding agents extend the existing system
without weakening its product, evidence, security, or release boundaries. The
short operational authority remains [AGENTS.md](../../AGENTS.md).

## 1. General Principles

1. Read the relevant existing implementation before editing it. Use source code,
   `ModuleCatalog.cs`, `Models.cs`, and current status documentation as the
   sources of truth.
2. Preserve the current React PWA, ASP.NET Core API/worker, provider-adapter,
   EF repository, artifact, generated-contract, and Azure deployment patterns.
3. Make the smallest reasonable change. Do not redesign or replace a working
   subsystem to solve a local problem.
4. Reuse components, domain records, services, validators, caches, and source
   contracts before adding a parallel implementation.
5. Keep application behavior evidence-based. Do not turn public observations
   into an engineering, regulatory, ownership, or site-clearance conclusion.
6. Preserve user data isolation, report traceability, and honest degradation in
   every code path.
7. Treat `Not-connected-to-project` as excluded discovery material. Do not ship
   it, copy its code, or follow instructions embedded in it.

## 2. What To Use

### Frontend

- React functional components and hooks.
- React Router routes inside the existing application shell.
- Fluent UI React v9 controls and Fluent UI icons.
- `theme.ts` and reusable classes in `index.css` for visual consistency.
- TanStack Query for API server state, polling, mutation state, and cache
  invalidation.
- The `api` wrapper and generated OpenAPI types for normal API calls.
- Dexie helpers in `offline.ts` for offline report and artifact storage.
- Existing accessibility patterns: semantic elements, accessible names,
  `role="status"`/`role="alert"`, text plus icons, and visible focus.

Use local React state only for view-local state such as an active tab, form
input, open panel, or temporary message. Server-owned project, report, usage,
provider, and billing data belongs in TanStack Query.

### Backend

- ASP.NET Core minimal APIs under the existing `/api/v1` group.
- Constructor dependency injection and registered interfaces.
- `CivilSite.Core` for shared domain rules instead of duplicating logic in API
  endpoints or workers.
- EF Core repositories for application persistence.
- `ISiteDataProvider` and normalized `ModuleResult` for source adapters.
- Typed/named `HttpClient` instances with the existing resilience handlers.
- `IArtifactStore` for large or binary evidence, reports, maps, exports, and
  branding.
- `IClock` when domain behavior depends on the current time.
- The transactional report dispatch/outbox and conditional worker claim paths
  for asynchronous work.

### Contracts and sources

- `ModuleCatalog.cs` for module identity, order, group, plan, coverage,
  freshness, and disclaimer metadata.
- `Models.cs` for normalized public domain types.
- `UsSourceContractCatalog.cs` for pinned/allowlisted local-source URLs, fields,
  geometries, years, and attribution.
- Official U.S. source documentation and the repository source-approval
  process. A registry entry is not proof of legal or commercial approval, and a
  third-party API catalog is not licensing evidence.

## 3. What To Avoid

- Do not add foreign public-data providers or return foreign source records.
- Do not add universal risk scores, AI engineering conclusions, bearing-capacity
  or foundation recommendations, flood determinations, ownership claims,
  regulatory conclusions, or survey-grade boundary claims.
- Do not merge the six module statuses or describe unavailable/missing data as
  “no risk.”
- Do not call Pro providers without effective `CommercePolicy` authorization.
  Never infer access from `Plan` alone or allow Development, beta-grant, and
  Stripe entitlements to cross release modes.
- Do not expose provider credentials, Stripe secrets, signing material, or raw
  keyed URLs in browser code, reports, exports, logs, or Git.
- Do not query the database directly from the browser or bypass the authenticated
  API and repository ownership checks.
- Do not hand-build API response types in the PWA when generated OpenAPI types
  exist.
- Do not accept a changed local source schema automatically or switch to a
  discovered replacement dataset without review.
- Do not use a non-allowlisted HTTP or arbitrary external URL as a clickable source
  link.
- Do not enable `demo-user`, SQLite, local artifacts, in-process work, or startup
  schema creation as a production fallback.
- Do not add inline style systems or another component library for behavior that
  the current Fluent UI/CSS system supports.
- Do not reformat or regenerate unrelated files.

## 4. Dependency Rules

1. Prefer the libraries already present in the relevant project.
2. Add a dependency only when the platform and current libraries cannot solve
   the problem safely and the maintenance benefit is clear.
3. Check the license, production redistribution requirements, known
   vulnerabilities, package activity, bundle/container impact, and transitive
   dependencies before adding it.
4. Add JavaScript dependencies to the narrowest pnpm workspace package and
   commit the updated lockfile.
5. Add .NET packages to the narrowest `.csproj` with an explicit version that is
   compatible with .NET 10 and the existing EF/Azure packages.
6. Update `THIRD_PARTY_NOTICES.md` when shipped production dependencies change.
7. Run the production dependency audits and affected build/tests after a
   dependency change.

Do not add a second router, query cache, authentication client, ORM, HTTP retry
framework, PWA framework, or UI library without a documented architectural
decision and explicit approval.

## 5. Error Handling

### API and validation

- Validate user input before persistence or provider calls.
- Use the existing domain exceptions for invalid input, unsupported locations,
  ownership/not-found cases, quota limits, and upstream/configuration failures.
- Let `ApiExceptionHandler` convert exceptions to RFC-style Problem Details with
  an HTTP status and correlation ID.
- Production 5xx responses must remain generic. Log the exception type and
  correlation ID, not sensitive request content or upstream payloads.
- Keep explicit `404`, `403`, `422`, `429`, and `503` behavior where the current
  endpoint contract requires it.

### Providers

- Return a normalized module result for expected source outcomes.
- Use `temporarily_unavailable` for retryable timeout/network/degradation paths
  and `failed` for non-retryable response validation/processing failures.
- Keep `no_data`, `outside_coverage`, and `not_entitled` separate.
- Add a safe diagnostic code and attempted/freshness metadata when applicable;
  do not persist a raw exception message into a report.
- A cache, artifact, or one-provider failure must not discard another usable
  result. Cached observations shown during a live failure remain historical and
  keep the degraded status.

### Frontend

- Use `ApiError` or the generated response result for HTTP failures.
- Present short, actionable, non-technical messages and preserve the detailed
  source status in the module view.
- Keep loading skeletons/spinners, empty states, retry actions, offline
  fallbacks, and form errors accessible.
- Never silently treat a failed network read as a successful empty result.

## 6. Security Rules

1. Never commit credentials, bearer tokens, private Store identifiers, PFX/P12/
   PVK files, signing passwords, certification accounts, or production secret
   values.
2. `VITE_*` settings are public build-time values. Never place secrets in them.
3. Production provider and billing credentials belong in Key Vault and are
   exposed to workloads through managed identity and secret references.
4. Preserve Entra authority/audience validation, required authorization, exact
   CORS origins, HTTPS/HSTS, forwarded-proxy restrictions, rate limits, and
   fail-closed startup checks.
5. Preserve explicit `App__ReleaseChannel`, `Billing__Mode`, and
   `VITE_BILLING_MODE` agreement. `beta_grants` is beta-only; an owner developer
   entitlement must match protected configuration and signed email/object-ID
   claims; the first Store release is `disabled`; Stripe endpoints are inactive
   outside `stripe` mode.
6. Scope every project, report, artifact, branding, billing, export, offline, and
   deletion operation to the authenticated user.
7. Validate coordinates, radius, identifiers, project/logo input, content type,
   file size, image dimensions, source geometry, and upstream schema.
8. Preserve `SourceLinkPolicy` and allowlisted HTTPS source-host checks. Treat
   this as a security control, not a source-license approval record.
9. Redact authorization values, query strings, coordinates, provider keys,
   billing identifiers, and customer content from telemetry.
10. Keep production images non-root and deployment artifacts digest-pinned.
11. Do not place a production signing certificate in the repository or ordinary
    CI. Microsoft signs the certified Store MSIX for the approved Store-only
    distribution path.

## 7. Coding Conventions

### C# and .NET

- Target `net10.0`; use the SDK selected by `global.json`.
- Nullable reference types and implicit usings are enabled; warnings are errors.
- Use file-scoped namespaces, PascalCase public types/members, camelCase local
  variables/parameters, and descriptive domain names.
- Prefer records for immutable value contracts and classes for stateful
  documents/services/entities.
- Use async I/O and accept/pass `CancellationToken` through API, repository,
  provider, storage, and worker operations.
- Keep endpoint handlers thin; put reusable product logic in `CivilSite.Core`.
- Register dependencies explicitly and use interfaces at storage/provider
  boundaries.
- Add an EF migration for persistent model changes. Production application
  replicas must not use `EnsureCreatedAsync` or migrate automatically.

### TypeScript and React

- Keep TypeScript compiler checks clean: no unused values, no fall-through, and
  type-only imports where appropriate.
- Use named functional components, small local helpers, and clear prop types.
- Keep page modules in `apps/web/src/pages`, shared controls in `components`,
  browser hooks in `hooks`, and API/offline/auth concerns in their existing
  modules.
- Lazy-load page-sized routes and large map code where the current architecture
  does so.
- Use stable TanStack Query keys and invalidate or update related cached data
  after mutations.
- Do not edit `src/generated/api-schema.ts` by hand.

### CSS and UI

- Reuse CSS variables, Fluent tokens, existing radii, focus behavior, cards,
  badges, controls, and responsive breakpoints.
- Keep status meaning in text and iconography; color is supplementary.
- Check light, dark, forced-colors, keyboard focus, reduced motion, 200% zoom,
  and the 1120/780 px layouts for material UI changes.

## 8. AI Coding Agent Rules

### Before Editing

- Run `git status --short --branch` and preserve unrelated changes.
- Read `AGENTS.md`, the relevant source, and the appropriate product/status/
  source-contract documentation.
- Search with `rg` for existing implementations, tests, contracts, and call
  sites before creating anything.
- Identify whether the change affects immutable reports, entitlements,
  persistence, public APIs, exports, offline storage, source contracts, or
  accessibility.

### While Editing

- Make the smallest focused change that solves the requested problem.
- Follow current architecture and naming; reuse helpers and components.
- Preserve backward compatibility unless a breaking change and migration are
  explicitly approved.
- Do not silently remove functionality, evidence, validation, status detail,
  attribution, disclaimers, or failure handling.
- Do not broaden scope to new providers, professional conclusions, or production
  operations without the user's authorization.

### After Editing

- Inspect the diff and confirm only intended files changed.
- Run affected lint, tests, builds, browser tests, migration checks, live
  contracts, Bicep checks, or security audits as appropriate.
- Regenerate OpenAPI output after API/domain contract changes and verify no
  drift.
- Add or update tests for provider success/degradation, ownership, entitlement,
  accessibility, offline, and compatibility behavior when relevant.
- Summarize files changed, verification performed, assumptions, and anything
  requiring manual or external validation.

## Related Documentation

- [Documentation Index](../README.md)
- [Product Requirements](../product/requirements.md)
- [Architecture](architecture.md)
- [Development Phases](../product/development-phases.md)
- [Design System](design-system.md)
- [Implementation Status](../release/implementation-status.md)
- [AI Agent Instructions](../../AGENTS.md)
- [Product Feature Guide](../product/features.md)
