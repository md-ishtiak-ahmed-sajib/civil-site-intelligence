# Civil Site Intelligence Privacy Policy — review-ready draft

> **Not yet approved for publication.** Before Microsoft Store submission, set
> the effective date and production HTTPS origin; approve the provisional retention periods; confirm the
> production processor locations and legal bases; and obtain qualified legal
> review. Do not describe this draft as final until that checklist is complete.

- **Effective date:** `[SET ON PUBLICATION]`
- **Last revised:** August 21, 2026
- **Operator:** Md Ishtiak Ahmed Sajib, operating as Sajib-Civil-Engineer-BD
- **Email:** ishtiaksajib.duengg@bec.edu.bd
- **Address:** Golabari, Puraton Bazar, Kurigram, Rangpur 5660, Bangladesh
- **Telephone:** +8801783889301

## 1. Scope

This policy describes how Civil Site Intelligence (the "Service") handles
information in its website, installable Progressive Web App, Microsoft Store
PWA/MSIX package, APIs, report exports, subscriptions, support processes, and
selected offline copies.

Civil Site Intelligence is a U.S.-focused preliminary site-screening product
for professional users. It is not a survey, engineering design, environmental
due-diligence opinion, flood determination, regulatory determination, or
professional advice.

## 2. Information we process

Depending on the features used, the Service processes:

- **Account and identity information:** name, email or username, identity-
  provider subject identifiers, authentication events, and account settings.
  Passwords and Microsoft account credentials are handled by the configured
  identity provider and are not stored as application passwords by the Service.
- **Project and location information:** project names, normalized addresses,
  WGS84 coordinates, selected map points, screening radii, and the time a site
  snapshot was created.
- **Report and evidence information:** normalized observations, geometries,
  distances, source records, evidence URLs, timestamps, units, coverage and
  precision notes, checksums, attention flags, reports, PDFs, CSV/GeoJSON
  exports, and offline-copy metadata.
- **Branding:** an optional company logo uploaded by a Pro subscriber.
- **Access information:** plan, report allowance, entitlement source, and beta
  access expiry. If a later release enables Stripe, this can also include
  Stripe customer/subscription identifiers, billing status, renewal period,
  cancellation state, and webhook event identifiers. Full payment-card details
  would be collected and processed by Stripe, not stored by Civil Site
  Intelligence.
- **Usage, security, and diagnostics:** report/job/provider identifiers,
  request correlation, timings, provider status, queue and export failures,
  authentication and billing-security events, device/browser class, and
  application telemetry needed to secure and operate the Service. Logs are
  designed not to contain provider keys, access tokens, complete authorization
  headers, payment-card data, or uploaded logo bytes.
- **Support information:** messages and contact details supplied when requesting
  help, account access, export, correction, or deletion.

No continuous or background device location is collected. A site location is
processed only when the user enters an address or coordinates, chooses a map
point, or otherwise submits a location for a requested feature.

## 3. How information is used

Information is used to:

- authenticate users and protect accounts;
- create, process, store, display, synchronize, cache, and export site reports;
- query applicable public-data providers and preserve evidence provenance;
- enforce Free, expiring private-beta Pro, and any separately approved future
  subscription limits;
- provide user-selected offline reports and clear them on the current device;
- prevent duplicate work, fraud, abuse, and unauthorized access;
- diagnose source failures, schema changes, performance, and security incidents;
- answer support, data-access, correction, export, and deletion requests; and
- comply with applicable legal, accounting, security, and Store obligations.

Civil Site Intelligence does not sell personal information and does not use
project locations for cross-context behavioral advertising.

## 4. Public-data queries and disclosures

When a report is requested, the Service may send the selected coordinates,
radius or context radius, address query, and minimum technical request metadata
to applicable authoritative sources. These can include the U.S. Census Bureau,
FEMA, NOAA/NWS/NCEI, USDA NRCS, USGS, EPA ECHO and AirNow, NREL, USFWS/NWI,
FHWA-derived storage, and approved state or local government portals. Data.gov
is used only for metadata discovery where described in the report.

Only information required by a documented query should be sent. Providers may
independently log requests under their own privacy notices and operational
policies. A provider's response is not evidence of site safety, regulatory
status, or absence of a condition.

## 5. Service providers

The production Service is expected to use:

- **Microsoft Azure** for hosting, databases, private object storage, queues,
  secrets, managed identities, networking, backups, and monitoring;
- **Microsoft Entra External ID** for email and Microsoft-account sign-in;
- **Azure Maps** for U.S. address search, maps, and report-map generation;
- **Stripe**, only if enabled in a future paid release, for checkout,
  subscription billing, customer-portal access, and payment events; and
- the government and official public-data sources described above to generate
  requested report evidence.

These providers process information under their own terms and privacy policies.
The production subprocessor list, hosting regions, and any required transfer
mechanisms must be confirmed before this policy is published.

## 6. Storage, cookies, and offline copies

The web application uses browser storage required for authentication state,
application settings, service-worker operation, and user-selected offline
reports. Selected report snapshots are stored in IndexedDB on the device.
Signing out or deleting an account clears local copies on the device performing
the action. The Service cannot remotely erase a device that never reconnects.

Cloud projects, snapshots, branding, and exports remain available until the
user deletes them or the account, subject to backup, security, fraud, billing,
and legal retention obligations. Source-specific response caches generally
expire from minutes to 30 days; versioned static-source material can remain
until its source version changes.

The provisional production retention schedule is: active account and report
data until user deletion; PostgreSQL backup recovery for 14 days; Blob recovery
versions for 14 days; diagnostic and security logs for 30 days; and, if Stripe
is later enabled, Stripe webhook audit records for 24 months without card
details. After successful
deletion, active application data is removed immediately and recovery copies
expire within 14 days. These periods remain subject to qualified legal review
before publication.

Stripe and government providers may retain their own records under their legal
and operational requirements.

## 7. Access, export, correction, and deletion

The Account page provides an application-data export and account-deletion
workflow. The operation removes application projects, report snapshots,
evidence metadata, entitlement metadata, stored exports, branding, and the
current device's offline copies. If a later release enables Stripe, deletion
first cancels an active subscription immediately and forfeits the remaining
paid period. A linked subscription cannot be deleted while Stripe cancellation
is unavailable. If cancellation or cleanup fails, deletion stops safely and can
be retried. Stripe may retain billing records it is legally required to keep.

Requests for access, correction, deletion, restriction, portability, objection,
or appeal can be sent to ishtiaksajib.duengg@bec.edu.bd. Identity verification
may be required before acting on a request. Rights vary by jurisdiction.

## 8. Security

Controls include tenant-scoped authorization, TLS, managed identities, private
artifact storage, secret isolation, signed and replay-resistant Stripe
webhooks, bounded provider requests, dependency lockfiles, production
migrations, logging redaction, monitoring, and account deletion. No internet
service or storage system can guarantee absolute security.

## 9. International processing

The operator is located in Bangladesh, the product focuses on U.S. sites, and
service providers may process information in other countries or regions. Before
publication, confirm the selected Azure regions and, if applicable, Stripe
regions, then document any transfer notices or safeguards required for the
initial markets.

## 10. Children

The Service is intended for professional users and is not directed to children
under 18. The operator does not knowingly solicit accounts from children.

## 11. Changes

Material changes will be posted at the production privacy URL with a revised
effective date and any notice required by applicable law. The current hosted
version governs the production Service.

## 12. Contact

- Md Ishtiak Ahmed Sajib
- Sajib-Civil-Engineer-BD
- Golabari, Puraton Bazar, Kurigram, Rangpur 5660, Bangladesh
- Email: ishtiaksajib.duengg@bec.edu.bd
- Telephone: +8801783889301

## Publication checklist

- Set the effective date and obtain counsel approval of the provisional retention periods.
- Confirm the production HTTPS origin, processor list, hosting regions, and support URL.
- Verify Store, Stripe, Azure, identity-provider, and data-source disclosures.
- Validate access, export, deletion, offline cleanup, and subscription
  cancellation only if a future paid release enables it.
- Obtain qualified privacy/legal review and record approval.
- Render and host this policy on the publisher-controlled Azure HTTPS production origin.
- Set `VITE_PRIVACY_URL` to that public URL before building the Store PWA.
