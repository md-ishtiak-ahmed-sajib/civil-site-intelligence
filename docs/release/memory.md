# Current Project Memory

This is the concise handoff for the next development session. Source code and
[implementation status](implementation-status.md) remain authoritative when a
statement here becomes stale.

## Completed Since Last Update

- Merged the repository release foundation through pull request #1 and the
  Azure-generated-hostname change through pull request #2. All 13 checks on the
  latter pull request passed before merge.
- Made a purchased custom domain optional. Bicep now uses the generated Azure
  Static Web Apps HTTPS origin for `App__PublicUrl` when `publicWebOrigin` is
  omitted.
- Signed in to the active Azure trial, registered required resource providers,
  created `rg-csi-beta-eus2`, and deployed the approved USD $100 monthly budget
  with 50%, 80%, and 100% notifications.
- Created a Basic beta ACR, pushed all six commit-tagged release images, created
  a Gen2/G2 Azure Maps account with local/shared-key authentication disabled,
  and created the Free-tier beta Static Web App.
- Azure assigned the beta PWA origin
  `https://happy-field-07fb5640f.7.azurestaticapps.net`; it responds over HTTPS.

## Current Status

The application source is on `main`, and the CI/security foundation is
release-candidate quality. This documentation refresh is intentionally
uncommitted until the publisher asks to preserve it. Azure beta preflight
resources exist, but the application stack is not deployed: the Static Web App
still serves the Azure placeholder and no API, worker, database, queue, storage,
or renderer is running in Azure. Nothing has been submitted to the Microsoft
Store.

The Azure portal reported the full USD $200 trial credit with 30 days remaining
on 2026-08-22. Pay-as-you-go was not enabled.

## Current Work

- Configure beta Entra External ID and its API scope/redirect URIs.
- Supply Stripe test configuration, AirNow/NREL keys, the monitored NWS contact,
  and approved FHWA/FDOT datasets without placing secrets in Git.
- Deploy the remaining Bicep application stack by immutable image digest, run
  migrations/imports, build the PWA with the generated Azure origins, and
  execute deployed validation.
- Complete source, accessibility, civil/environmental, privacy/legal, billing,
  Partner Center, hidden-release, and seven-day-soak gates.

## Next Task

After explicit owner approval for the OAuth configuration, create the beta
Microsoft Entra External ID application/API registration and configure the
Static Web Apps beta origin as its redirect URI. Record identifiers in the
restricted release record, never secrets in Markdown or Git.

## Important Changes

- Hosting decision: use Azure-generated `*.azurestaticapps.net` and
  `*.azurecontainerapps.io` HTTPS origins. A purchased custom domain is optional.
- Infrastructure contract: `publicWebOrigin` is optional; Bicep derives it from
  the Static Web Apps `defaultHostname` when absent.
- Azure Maps had to use East US because `Microsoft.Maps/accounts` was unavailable
  in East US 2. All other created beta resources remain in East US 2.
- Release images are tagged with the merged `main` commit and recorded by
  SHA-256 digest in the ignored restricted release record.
- No application API, route, database, report schema, environment-variable
  name, entitlement, quota, module status, dependency, or design convention
  changed in the Azure-hostname work.

## Known Issues

- ACR Tasks is disabled for this trial subscription (`TasksOperationsNotAllowed`).
  The verified fallback is local Docker build plus authenticated push to ACR.
- The beta Static Web App is only a provisioned HTTPS shell; it does not contain
  the Civil Site Intelligence build yet.
- The full production-style Azure deployment is blocked on identity, billing,
  provider credentials, approved import files, and final configuration.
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

Last reviewed: 2026-08-22
