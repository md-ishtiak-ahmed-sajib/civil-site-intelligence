# Microsoft Store submission draft

> Owner review required. Replace every remaining bracketed value, obtain legal approval, and validate current Partner Center fields and Store policies before submission.

## Product identity

- Store name: **Civil Site Intelligence**
- Package/Identity/Name: `Sajib-Civil-Engineer-BD.CivilSiteIntelligence`
- Package/Identity/Publisher: `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13`
- Package/Properties/PublisherDisplayName: `Sajib-Civil-Engineer-BD`
- Store ID: `9PGHVHW7RJ1Z`
- Store URL: `https://apps.microsoft.com/detail/9PGHVHW7RJ1Z`
- Store protocol URL: `ms-windows-store://pdp/?productid=9PGHVHW7RJ1Z`
- Product type: PWA packaged as MSIX through PWABuilder
- Price: Free download
- Initial market: United States
- Primary category: Productivity
- Secondary category: Business, if available

## Short description

Preliminary U.S. civil site screening with sourced flood, terrain, soils, water, environmental, and bridge evidence.

## Description

Civil Site Intelligence helps civil consultants assemble an early, evidence-backed view of a U.S. site before a field visit. Select an address, coordinates, or map point and screen public data within a configurable radius. Modules complete independently, so available evidence is delivered even when another public source is delayed or outside coverage.

Reports retain provider attribution, retrieval time, units, coverage notes, source references, and explicit limitations. Completed snapshots can be reviewed interactively, saved for offline access, or exported as a PDF. Pro subscribers can also export CSV and GeoJSON, remove the Free PDF watermark, and add a company logo.

This product provides preliminary screening only. It is not a survey, engineering design, environmental due-diligence opinion, flood determination, regulatory-compliance determination, or professional advice.

## Features

- Address, WGS84 coordinate, and map-point site entry
- 0.25, 0.5, 1, 2, or 5-mile screening radius
- Independent Census, FEMA, NOAA/NWS, USDA NRCS, USGS, EPA, NREL, USFWS/NWI, FHWA, and vetted state/local evidence modules
- U.S.-only location validation, enriched conditions/climate/seismic/air/solar/wetland/land-cover context, and pilot local intelligence
- Honest `no data`, `outside coverage`, and provider-unavailable states
- Source-level evidence appendix and deterministic attention items
- PDF, CSV, and GeoJSON exports according to plan entitlement
- User-selected completed reports available offline
- Keyboard-complete light, dark, and Windows high-contrast UI

## Subscription disclosure

Civil Site Intelligence Pro costs USD $19 per month and is purchased through Stripe on the product website. Pro includes up to 25 report runs per billing month, up to 100 saved projects, unwatermarked PDF reports, company-logo branding, and CSV/GeoJSON export. There are no automatic overage charges. Normal cancellation preserves Pro access through the paid period. Failed payments receive a seven-day grace period; account deletion cancels Pro immediately and forfeits remaining paid access. Existing reports remain readable afterward. Free includes two runs per calendar month, five projects, and watermarked PDF reports.

## Certification notes

1. Sign in with the supplied certification account using email or Microsoft identity.
2. The app requires internet access to start a new scan because it queries public U.S. government sources. A completed report explicitly saved offline remains readable without a connection.
3. The certification account should have at least two Free runs remaining, or use the separately supplied Pro test account to exercise Pro export and branding.
4. Create a report from a U.S. address or coordinates. Providers run independently; a partial report is an intentional valid result when a source is unavailable.
5. Stripe checkout is optional for normal Free use. Test-mode billing instructions are `[PROVIDE SECURELY IN PARTNER CENTER NOTES]`.
6. Project coordinates and account identifiers are stored in the cloud. Account export and deletion are available under Account. Offline copies are cleared from the current device on sign-out or deletion.
7. The app never presents a missing source as no risk. It prominently states the preliminary-screening limitation in the report and exported PDF.
8. Support: `[SUPPORT URL]` / `ishtiaksajib.duengg@bec.edu.bd`. Privacy: `[PRIVACY URL]`. Terms: `[TERMS URL]`.

Do not place test credentials in this file. Supply them only through Partner Center's protected certification-notes field. The canonical review-ready policy source is the [privacy policy](../legal/privacy-policy.md); it must be approved and hosted before submission.

## Asset and questionnaire record

- At least four current screenshots: Projects, New Report, completed Report/Map, and Evidence or PDF preview
- Square 192 and 512 pixel PWA icons are in `apps/web/public/icons`; generate any additional Partner Center sizes from the approved master artwork
- IARC answers: professional/productivity utility; no user-generated public content, gambling, violence, sexual content, controlled substances, or unrestricted web browsing
- Location disclosure: the app uses a location explicitly entered or selected by the user; it does not request continuous/background device location
- Account and personal-data disclosure: accounts, saved site locations, billing identifiers, and optional company branding are processed
- Test account credentials: `[STORE-ONLY TEST ACCOUNT — PROVIDE IN PARTNER CENTER, NEVER COMMIT]`

## Publisher contact record

- Developer/publisher display: **Sajib-Civil-Engineer-BD**
- Individual operator: **Md Ishtiak Ahmed Sajib**
- Public privacy email: `ishtiaksajib.duengg@bec.edu.bd`
- Public postal address: Golabari, Puraton Bazar, Kurigram, Rangpur 5660, Bangladesh
- Public telephone: `+8801783889301`
- Production Azure HTTPS origin and hosted privacy/terms/support/account-data URLs: `[CONFIGURE BEFORE SUBMISSION]`
- Legal/privacy approval: `[REQUIRED BEFORE SUBMISSION]`
- Partner Center account-type review for the `Sajib-Civil-Engineer-BD` publisher name: `[VERIFY COMPANY-ACCOUNT REQUIREMENT BEFORE SUBMISSION]`
