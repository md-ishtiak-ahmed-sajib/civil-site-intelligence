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
- Created the United States beta External ID tenant, protected GitHub `beta`
  and `production` environments, and a passwordless beta OIDC trust restricted
  to `main` and `rg-csi-beta-eus2`. The production environment has no Azure
  credential.
- Registered separate single-tenant API and SPA applications without secrets,
  exposed and consented only `access_as_user`, created the SPA-only
  `CSI_Beta_SignUpSignIn` email/password flow, and recorded the non-secret
  authority, audience, scope, client, and issuer values in GitHub `beta`.
- Split API and SPA deployment authorities, added CIAM issuer-host allowlisting,
  made the issuer host mandatory for production PWA builds, and required the
  delegated API scope on authenticated API routes.
- Disabled Security Defaults in the beta External ID tenant and immediately
  replaced it with the enabled `CSI Beta - Require MFA` Conditional Access
  policy. The policy covers all users, targets only Civil Site Intelligence
  Web, and requires multifactor authentication.
- Completed the first owner-controlled External ID sign-up/sign-in and MFA
  interaction. Microsoft returned an authorization result to the exact beta
  `/app` redirect. The Azure placeholder returned 404 because the PWA and its
  MSAL callback route are not deployed yet; no OAuth error was shown.
- Created a private, United States-only Partner Center draft for the owner's
  Microsoft account. Saved the Free price, Productivity/Business categories,
  English (United States) listing copy, generated IARC ratings, Free-only test
  instructions, and a manual publishing hold. No package, screenshots,
  credentials, certification submission, or publication action was added.

## Current Status

The beta-commerce foundation is merged. The current External ID configuration
change is locally verified on `codex/entra-beta-auth`; pull request #4 is open,
mergeable, and passed its CI/security checks. Human review and merge remain
required, and the pull request must not be merged automatically.
Azure beta preflight resources, the U.S. External ID tenant, API/SPA
registrations, user flow, app-scoped MFA policy, and beta GitHub OIDC trust
exist, but the application stack is not deployed: the Static Web App still
serves the Azure placeholder and no API, worker, database, queue, storage,
renderer, migration, or release-operations job is running in Azure. Partner
Center contains an incomplete private draft; nothing has been submitted for
certification or published.

The Azure portal showed USD $199.78 trial credit remaining, expiring September
21, 2026. Pay-as-you-go is not enabled and must not be enabled during beta
without explicit financial approval.

## Current Work

- Obtain human review of pull request #4 and merge the verified External ID
  authority/scope changes only after approval; do not merge automatically.
- Supply AirNow/NREL keys and approved FHWA/FDOT datasets without placing
  secrets in Git. The NWS contact is
  `CivilSiteIntelligence/1.0 (+mailto:ishtiaksajib.duengg@bec.edu.bd)`.
- Deploy the remaining Bicep application stack by immutable image digest, run
  migrations/imports, build the PWA with the generated Azure origins, and
  execute deployed validation.
- Complete the Partner Center draft after the deployed app exists: hosted legal
  URLs, screenshots, package, protected certification credential, IARC legal
  attestation, certification, private release, and seven-day soak remain open.

## Next Task

Obtain human review of pull request #4 and merge it only after approval. Do not
merge automatically.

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
- Deployment authentication decision: GitHub's `beta` environment uses a
  federated Azure credential restricted to the environment and `main`, with
  Azure access limited to the beta resource group. No client secret is used.
- External ID decision: the API uses the versioned tenant authority and client-
  ID audience; the SPA uses the friendly CIAM authority and allowlists the GUID
  issuer host. API/SPA registrations have no credentials, and the API accepts
  only tokens carrying delegated `access_as_user`.
- Beta MFA decision: Security Defaults is disabled only in the beta External ID
  tenant and is replaced by the enabled `CSI Beta - Require MFA` Conditional
  Access policy for all users of only Civil Site Intelligence Web.
- Store-release control: the initial draft is private, U.S.-only, Free-only,
  not discoverable, and held from publishing until the publisher selects
  `Publish now` after certification.
- The report API remains backward compatible. `UsageSummary` and entitlement
  persistence add nullable commerce/source/expiry fields; a fifth EF migration
  applies those columns.

## Known Issues

- ACR Tasks is disabled for this trial subscription (`TasksOperationsNotAllowed`).
  The verified fallback is local Docker build plus authenticated push to ACR.
- The beta Static Web App is only a provisioned HTTPS shell; it does not contain
  the Civil Site Intelligence build yet. A successful External ID callback to
  `/app` therefore displays Azure's expected 404 placeholder until deployment.
- The full production-style Azure deployment is blocked on the deployed
  MSAL/token authorization test, provider credentials, refreshed image digests,
  approved import files, and final configuration. Stripe is not a beta or
  first-Store-release blocker.
- The Partner Center draft is intentionally incomplete. Hosted legal URLs,
  real screenshots, a package, and a protected certification account require a
  deployed release candidate. Partner Center already reports the IARC rating
  step complete.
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
