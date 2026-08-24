# Microsoft Store and PWABuilder release guide

This is the canonical production-packaging and Store-submission guide. Do not
submit a local development URL or package. Complete the
[implementation status](implementation-status.md) and record every owner input
and approval in the [owner release checklist](owner-release-checklist.md).

## 1. Prepare the production application

Deploy the complete application to a stable HTTPS origin controlled by the
publisher. The generated Azure Static Web Apps `*.azurestaticapps.net` hostname
is the approved no-domain-cost option; a purchased custom domain is optional.
Before packaging, production must have:

- Microsoft Entra tenant authentication and a tested account lifecycle.
- Azure Maps search, browser maps, tokens, and static report maps.
- `Billing__Mode=disabled` and `VITE_BILLING_MODE=disabled`; the first Store
  release is Free-only and must not expose checkout or paid subscription UI.
- Required provider credentials stored in Key Vault.
- PostgreSQL/PostGIS, non-public report artifacts, Service Bus, migrations,
  backups, and current approved FHWA/FDOT imports.
- Production monitoring and alerts for authentication, reports, providers,
  queues, PDFs, billing, schema changes, and rejected foreign records.
- Tested account export and retry-safe deletion.
- Approved privacy, terms, support, export, and deletion pages on HTTPS.
- Completed accessibility, security, billing, offline, PDF, provider-failure,
  representative-site, legal, and professional reviews.

Follow the [deployment runbook](../operations/deployment.md). Never place
provider or Stripe secrets, passwords, certification accounts, private Store
identifiers, or signing files in the PWA, Git, screenshots, or listing.

## 2. Verify the Partner Center identity

Verify that the **Civil Site Intelligence** name reservation is active. A Store
reservation is not trademark clearance. Also verify the publisher account type
against current Microsoft policy and complete any required company-account
verification before submission.

Use only these approved packaging values:

| Field | Value |
| --- | --- |
| App name | Civil Site Intelligence |
| Package identity name | `Sajib-Civil-Engineer-BD.CivilSiteIntelligence` |
| Publisher | `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13` |
| Publisher display name | `Sajib-Civil-Engineer-BD` |
| Store ID | `9PGHVHW7RJ1Z` |

Do not commit the Package Family Name, Package SID, MSA app ID, certification
credentials, or other private Partner Center information. Follow the
[code-signing policy](code-signing-policy.md). Microsoft signs the certified
Store MSIX, so no production PFX or purchased commercial certificate is needed
for this Store-only route.

## 3. Package the production PWA

1. Open the deployed PWA in Edge and test authentication, reports, Free quotas,
   exports, offline reading, legal links, and account deletion.
2. Enter the production HTTPS URL in [PWABuilder](https://www.pwabuilder.com/).
3. Resolve material manifest, service-worker, icon, HTTPS, and security findings.
4. Select **Package for stores > Windows**.
5. Enter the exact Partner Center identity above and generate the Windows Store
   package.
6. Verify the package manifest identity and SHA-256 checksum and retain the
   clean commit, locked dependencies, package version, SBOMs, scan results, and
   publisher approval in the restricted release record.
7. Test install, launch, shortcut/protocol launch, upgrade, offline behavior,
   update prompting, and uninstall on clean supported Windows 10 and 11 systems.

Optional local WACK testing is only a preflight; Microsoft marks WACK
deprecated, and Partner Center preprocessing and certification are authoritative.

## 4. Complete the Partner Center submission

1. Open the reserved product and start a submission.
2. Set the Store download price to **Free**, the initial market to **United
   States**, and the primary category to **Productivity**. Use **Business** as a
   secondary category only if offered.
3. Upload the PWABuilder-generated package.
4. Complete pricing and availability, properties, age rating, packages, Store
   listing, privacy information, and submission options.
5. Use the reviewed [Store submission draft](store-submission-draft.md) and
   provide final listing text, icon set, Free-only commerce disclosure, privacy URL,
   terms URL, support contact, and at least four current screenshots.
6. Supply a working Free certification identity and instructions only through
   Partner Center's protected field—never through Git.
7. Explain online data dependencies, the Free allowance, unavailable Pro-only
   modules, partial results, location handling, offline limits, and the
   preliminary-screening boundary in certification notes. State clearly that
   this version has no purchase flow or paid subscription.

## 5. Certification evidence

Retain evidence for:

1. Lighthouse and PWABuilder manifest, service-worker, accessibility, PWA, and
   security checks against production.
2. Clean package install, launch, upgrade, protocol/shortcut launch, offline
   launch, update prompt, and uninstall.
3. Keyboard-only use, screen reader, Windows high contrast, dark theme, and
   200% zoom.
4. Free quota enforcement, disabled billing routes/UI, expired beta-grant
   isolation from production, and deletion retries.
5. Provider degradation and immutable report/evidence/checksum consistency
   across PDF, exports, and offline copies. Static maps remain best-effort and
   do not reproduce every interactive map layer.

## 6. Hidden release and seven-day soak

Publish the first certified submission as hidden or direct-link only. During at
least seven days, require:

- No unresolved security or commerce-mode incidents.
- Report orchestration p95 below 90 seconds.
- PDF success at least 99%.
- Hard report failure below 2%.
- No unexplained queue backlog or source-contract rollover.

Correct every authentication, commerce, privacy/deletion, provider, monitoring,
offline, and PDF defect before enabling public discoverability.

## 7. Updates after publishing

Ordinary hosted frontend, API, worker, and service-worker releases normally do
not require a new Store package. Use the controlled production release process.

Create a new PWABuilder package and Partner Center submission when the manifest
identity, name, icons, scope, start URL, capabilities, or package metadata
changes.

A later paid/Stripe release is a separate product-policy and legal change. It
must revalidate Store commerce policy, billing disclosures, account deletion,
webhooks, pricing, taxes/refunds, and certification accounts before enabling
`stripe` mode.

## Current Microsoft guidance

- [Turn a website into a high-quality Store PWA](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/pwa/turn-your-website-pwa)
- [Microsoft Store PWA submission checklist](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/pwa/create-app-submission)
- [Microsoft code-signing guidance](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options)
- [Current Microsoft Store policies](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)

## Related documentation

- [Documentation index](../README.md)
- [Local development](../engineering/local-development.md)
- [Deployment runbook](../operations/deployment.md)
- [Owner release checklist](owner-release-checklist.md)
- [Store submission draft](store-submission-draft.md)
- [Privacy policy](../legal/privacy-policy.md)
- [Terms of use draft](../legal/terms-of-use-draft.md)
- [Support page](../legal/support.md)
- [Account data controls](../legal/account-data.md)
