# Current Project Memory

This is the concise handoff for the next development session. Source code and
[implementation status](implementation-status.md) remain authoritative when a
statement here becomes stale.

## Completed Since Last Update

- Added fail-closed `disabled`, `beta_grants`, and `stripe` commerce modes.
  Development Local Pro and expiring private-beta grants cannot authorize Pro
  access in another release channel; Stripe routes are unavailable outside
  `stripe` mode.
- Added nullable entitlement source/expiry contracts, their EF migration,
  matching OpenAPI/client fields, and a restricted beta-only Container Apps job
  for granting, showing, or revoking tester access.
- Parameterized Bicep to reuse the existing Free Static Web App and Azure Maps
  account, assign Azure Maps Data Reader to the API identity, and require
  AirNow/NREL or Stripe secrets only in applicable commerce modes.
- Added a protected OIDC Azure release workflow with Bicep `what-if`, optional
  deployment, and short-lived Static Web Apps deployment-token retrieval.
- Verified the updated frontend, .NET, browser, OpenAPI, EF, PostGIS, Bicep,
  dependency, secret, and live-provider checks locally on 2026-08-24.

## Current Status

The beta-commerce and deployment change set is locally verified. The exact
commit used for Azure must also be merged through a green reviewed pull
request. Azure beta preflight resources exist, but the application stack is not
deployed: the Static Web App still serves the Azure placeholder and no
API, worker, database, queue, storage, renderer, migration, or release-operations
job is running in Azure. Nothing has been submitted to the Microsoft Store.

The Azure portal showed USD $199.78 trial credit remaining, expiring September
21, 2026. Pay-as-you-go is not enabled and must not be enabled during beta
without explicit financial approval.

## Current Work

- Configure beta Entra External ID, API scope/redirect URI, and GitHub OIDC
  access after action-time owner confirmation.
- Supply AirNow/NREL keys and approved FHWA/FDOT datasets without placing
  secrets in Git. The NWS contact is
  `CivilSiteIntelligence/1.0 (+mailto:ishtiaksajib.duengg@bec.edu.bd)`.
- Deploy the remaining Bicep application stack by immutable image digest, run
  migrations/imports, build the PWA with the generated Azure origins, and
  execute deployed validation.
- Complete source, accessibility, civil/environmental, privacy/legal, commerce,
  Partner Center, hidden-release, and seven-day-soak gates.

## Next Task

After the exact release commit passes GitHub checks and is merged, obtain
explicit action-time approval to create the beta Entra External ID
registrations and GitHub OIDC trust. Configure the Static Web Apps beta origin
as the SPA redirect URI and record only non-secret identifiers in the protected
GitHub environment.

## Important Changes

- Hosting decision: use Azure-generated `*.azurestaticapps.net` and
  `*.azurecontainerapps.io` HTTPS origins. A purchased custom domain is optional.
- Commerce contract: `App__ReleaseChannel`, `Billing__Mode`, and
  `VITE_BILLING_MODE` are mandatory release controls. Private beta uses
  `beta_grants`; the first Store release uses `disabled`; Stripe remains dormant.
- Infrastructure contract: `publicWebOrigin` is optional; Bicep derives it from
  the Static Web Apps `defaultHostname` when absent. `azureMapsAccountName` and
  `staticWebAppSku=Free` preserve the existing beta resources.
- Azure Maps had to use East US because `Microsoft.Maps/accounts` was unavailable
  in East US 2. All other created beta resources remain in East US 2.
- Release images are tagged with the merged `main` commit and recorded by
  SHA-256 digest in the ignored restricted release record.
- The report API remains backward compatible. `UsageSummary` and entitlement
  persistence add nullable commerce/source/expiry fields; a fifth EF migration
  applies those columns.

## Known Issues

- ACR Tasks is disabled for this trial subscription (`TasksOperationsNotAllowed`).
  The verified fallback is local Docker build plus authenticated push to ACR.
- The beta Static Web App is only a provisioned HTTPS shell; it does not contain
  the Civil Site Intelligence build yet.
- The full production-style Azure deployment is blocked on Entra/OIDC creation,
  provider credentials, refreshed image digests, approved import files, and
  final configuration. Stripe is not a beta or first-Store-release blocker.
- The trial credit expiry is a time limit. Do not upgrade billing without the
  publisher's explicit approval at that time.
- Deployed 18-site, accessibility, load/security/failure, billing, deletion,
  backup/restore, checksum-parity, professional, legal, Store certification,
  and seven-day-soak evidence remains incomplete.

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

Last reviewed: 2026-08-24
