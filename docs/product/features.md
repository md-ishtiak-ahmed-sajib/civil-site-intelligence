# Civil Site Intelligence — product feature guide

## What Civil Site Intelligence is

Civil Site Intelligence is a U.S.-only app for early civil-site screening. It gathers public information about a chosen location, puts it into one clear report, and records where every result came from.

It helps consultants, developers, planners, students, and land buyers ask better questions before they pay for a field visit or specialist study. It can show public flood mapping, terrain, soils, water, environmental records, weather, and other context around a site.

It is **not** a survey, engineering design, geotechnical investigation, flood determination, environmental due-diligence opinion, permit decision, or professional advice. A missing record never means that a problem is absent. Important findings must be verified with the relevant agency and qualified professionals.

> **Current stage:** This is a U.S.-only beta foundation. A source may need a production key, a scheduled data import, or a live official service before it can return information. The app shows that openly instead of guessing.

## Who can use it

- **Civil consultants:** prepare an early desk review and a list of questions for the project team.
- **Developers and land buyers:** compare public context before ordering specialist work.
- **Planners and project managers:** keep a sourced record of early site research.
- **Students and researchers:** learn how public sources describe a U.S. location.

The app starts an investigation; it does not finish one.

## How to create a report

1. Sign in through the account methods configured in the production Microsoft
   Entra tenant. Local Development uses a clearly labeled demo identity instead.
2. Search for a U.S. address, enter WGS84 latitude/longitude, or select a map point. Non-U.S. sites are rejected before a report run is used.
3. Choose a radius: **0.25, 0.5, 1, 2, or 5 miles**. The default is 1 mile.
4. Generate the report. Each source runs independently, so one delayed source does not stop other sections from appearing.
5. Review the map, observations, attention items, source dates, evidence, and limitations.
6. Save the completed snapshot, refresh it when current information matters, export it, or make it available offline.

A new report or refresh uses a run only after at least one entitled source returns usable information. Opening, downloading, or regenerating an existing snapshot does not use another run.

## What every report includes

- An interactive map with site marker, radius, available source layers, legend, opacity controls, and source links when Azure Maps is configured; otherwise the app shows a coordinate-based fallback.
- An immutable snapshot: it preserves what the source returned at the time of the report.
- An evidence appendix with provider, source link, retrieval time, effective date when available, units, coverage note, checksum, and disclaimer.
- Source-specific attention items that point to facts needing review. They are not a risk score or an engineering conclusion.
- Honest statuses for unavailable, out-of-coverage, no-data, and Pro-only modules.

## Core screening modules — Free

| Feature | What it can show | Benefit | Important limit |
| --- | --- | --- | --- |
| Flood | FEMA mapped flood zone, special-flood-hazard indication, panel context, and features | Quickly identifies public FEMA mapping to check | Not a flood determination. Mapping can change and does not cover every flood mechanism. |
| Terrain | Point elevation, sampled elevation range, approximate slope, datum, and resolution | Identifies obvious relief and grading questions early | Not a survey, grading surface, or cut/fill calculation. |
| Soils | NRCS map units, major components, drainage, hydrologic group, hydric rating, slope, and available restrictive-layer context | Helps prepare questions for a geotechnical or drainage review | Not a bearing-capacity or foundation recommendation. Soil maps are generalized. |
| Water | Nearby mapped hydrography, monitoring locations, available series, and distances | Shows public water and drainage context | Missing records do not prove that water or drainage constraints are absent. |
| Environment | Nearby EPA-regulated facilities and reported compliance/enforcement indicators | Identifies public records that deserve follow-up | A record does not prove contamination or current compliance. |
| Transportation | Nearby FHWA NBI/SNBI bridge inventory and condition fields after annual import | Provides bridge context near a route or site | It stays unavailable until the current FHWA dataset is imported. It is not a traffic or capacity study. |

## Context modules

| Feature | Plan | What it can show | Benefit | Important limit |
| --- | --- | --- | --- | --- |
| Jurisdiction | Free | State, county, place, tract, block, and FIPS codes | Identifies the public geography used by the report | Geography alone does not identify the permitting authority. |
| Conditions | Free | Active NWS alerts, latest official observation, and next 24-hour forecast | Adds time-sensitive weather context | A snapshot, not emergency alerting or design-weather data. |
| Climate | Pro | 1991–2020 temperature, precipitation, and snowfall normals from a qualified station within 50 miles | Adds long-term climate context | Not design rainfall, drainage criteria, or a prediction. The station can be away from the site. |
| Seismicity | Pro | Ten-year USGS M2.5+ earthquake catalog within 100 miles | Shows historic nearby earthquake observations | Not a seismic design value or hazard classification. |
| Air Quality | Pro | Current U.S. AirNow observations and forecast within 25 miles | Provides public air-quality context | Preliminary, non-regulatory data that may describe a nearby reporting area. |
| Solar Resource | Pro | Reference plane-of-array solar resource and weather-station/model context | Adds early solar-resource context | Not an energy-production, financial, or solar-system design estimate. |
| Wetlands | Pro | Mapped National Wetlands Inventory wetland/deepwater features inside the selected radius | Identifies mapped features needing review | NWI does not establish regulatory jurisdiction or a wetland boundary. |
| Land Cover | Pro | Latest Annual NLCD center class and impervious-surface context | Gives a broad view of mapped land cover | Remote-sensing context is generalized, not a survey boundary or current site condition. |

Climate, seismicity, and air quality use their own fixed source context distances of 50, 100, and 25 miles. Other site-based modules use the radius chosen for the report.

## Local Context — Pro pilot packs

Local Context uses official state or local open-data sources only. Zoning and land-use results apply to the selected point. Nearby permits, projects, traffic, and infrastructure use the chosen radius and return up to 100 matching records, sorted by distance when coordinates are available; the app says when a longer result set has been truncated.

| Area | Current official context | Benefit | Important limit |
| --- | --- | --- | --- |
| New York City | PLUTO, zoning, DOB permits and violations, traffic counts, street closures, capital projects, and catch basins | Useful urban development and drainage context | Pilot records are not a permit decision, ownership record, or surveyed boundary. |
| Chicago | Zoning, building permits, building violations, average daily traffic, and roadway-construction moratoriums | Useful nearby development and roadway context | Coverage and fields depend on the live city datasets. |
| Washington, DC | Zoning, building/occupancy permits, traffic volume, ProTrack projects, MS4 sewer sheds, and storm sewer layers | Brings several city infrastructure views together | IDs/layers are pinned and schema-monitored, but every changed contract still requires manual approval. |
| Texas | TxDOT roadway inventory and planned projects | Shows public roadway class, available AADT, lanes, surface, and nearby projects | Does not claim statewide zoning or permit coverage. |
| California | Statewide north/south zoning, General Plan Land Use, and Caltrans AADT | Adds planning and traffic context | Planning polygons are not surveyed site boundaries. |
| Florida | Weekly imported FDOT roadway inventory/AADT plus active traffic-monitoring stations | Adds versioned public roadway and traffic context | Production remains unavailable until the first approved weekly snapshot is imported. It is not a capacity study. |
| Other U.S. locations | Official Data.gov metadata links where available | Helps discover possible official local sources | Discovery links are not facts about the site and are not evidence. |

## Product options

| Option | What it does | Advantage | Trade-off or limit |
| --- | --- | --- | --- |
| Address, coordinates, or map point | Selects the report location | Flexible for early studies and incomplete addresses | The user must choose and document a meaningful point. It is not a parcel boundary. |
| Screening radius | Sets nearby search area from 0.25 to 5 miles | Focuses on the site or looks at wider surroundings | Large radii can return more records and make review harder. |
| Interactive map and layers | Shows site marker and available source features | Makes spatial relationships easier to understand | Features are source context, not proof of boundary or jurisdiction. |
| Attention items | Applies deterministic rules to FEMA SFHA, sampled terrain slope, NRCS hydric/group-D soils, ECHO formal actions, FHWA condition fields, NWS alerts, AirNow categories, and NWI intersection | Helps users notice facts needing review | Not a risk score or engineering conclusion. Terrain slope is derived from public elevation samples and requires professional review. |
| Immutable snapshot | Preserves results as they were generated | Supports traceability and repeatable review | A snapshot becomes old; use Refresh when current information matters. |
| Refresh | Creates a new source snapshot | Checks revised or live sources again | May use a run when usable data returns. It never overwrites the older snapshot. |
| Evidence appendix | Shows provider, source link, dates, checksum, coverage, and disclaimer | Makes source checking straightforward | Still requires professional interpretation. |
| PDF | Creates a printable report | Easy to share and archive | The production Playwright renderer creates the styled U.S. Letter report; the supported local fallback is reduced and text-only. Free PDFs are watermarked. |
| CSV and GeoJSON | Exports observations and available geometry | Useful for spreadsheets and GIS | Pro only. A point can be used when full source geometry is unavailable. |
| Offline copies | Saves a completed user-selected report and its required evidence files for reading later | Useful for travel and site visits | New scans and live refreshes are disabled offline; data are historical snapshots. The static basemap is best-effort, so a coordinate fallback may appear. |
| Light, dark, and high-contrast themes | Changes the display theme | Supports varied working conditions and accessibility preferences | Browser, device, and user settings still affect the final display. |
| Keyboard support | Enables keyboard-only navigation with visible focus | Improves accessibility and speed | Manual WCAG testing remains a beta release task. |
| Account export and deletion | Exports application data and removes application projects/reports | Gives users control over stored data | If Stripe commerce is enabled in a later release, deletion first cancels the active subscription and forfeits remaining paid access. Offline copies clear only on devices where the user signs out or deletes the account. |

## Free and Pro plans

The plan catalog below describes implemented limits and capabilities, not what
every release offers. Local Development enables a labeled Local Pro account.
The invitation-only beta can grant Pro temporarily without collecting payment.
It can also give the configured application owner Beta Developer Pro without a
subscription. That owner access is limited to the private beta, uses normal Pro
quotas, and is bound to signed External ID email and immutable object-ID claims.
The first Microsoft Store release is Free-only: Pro modules display `not
entitled`, and no Stripe checkout is offered. Stripe billing is retained for a
possible later release after separate legal and operational approval.

| Item | Free | Pro — displayed product price: USD $19/month |
| --- | --- | --- |
| Report runs | 2 per calendar month | 25 per billing month |
| Saved projects | 5 | 100 |
| Core modules, Jurisdiction, and Conditions | Included | Included |
| Climate, Seismicity, Air Quality, Solar Resource, Wetlands, Land Cover, and Local Context | Shown as `not entitled`; no upstream call is made | Included when source access and required production credentials are available |
| PDF | Included with watermark | Included without watermark |
| Company logo on PDF | Not included | Included |
| CSV and GeoJSON | Not included | Included |
| Overages | No automatic extra charges | No automatic extra charges |
| Cancellation and failed payment | Not applicable | Normal cancellation keeps access through the paid period. A failed payment has a seven-day grace period; account deletion cancels immediately and forfeits the remaining period. Existing reports remain readable. |

The Stripe-mode interface is configured to display USD $19/month. That mode is
not enabled for the private beta or first Store release. Before any later paid
release, the publisher must confirm legal availability and that the configured
Stripe Pro Price ID has the intended amount, currency, and billing interval.

## What report statuses mean

| Status | Plain-English meaning | What to do |
| --- | --- | --- |
| Available | The source returned usable information | Read the evidence and limitation before relying on it. |
| No data | The source answered but found no matching record | Do not read this as “no risk.” Check the source method and consider other research. |
| Outside coverage | The source does not publish coverage for this location or feature | Use another official source or specialist review if it matters. |
| Temporarily unavailable | The source could not be reached or is temporarily degraded | Retry or refresh later; check the source directly if urgent. |
| Not entitled | The feature requires Pro, so no provider call was made | In private beta, invited testers may request an expiring grant; the configured owner may use Beta Developer Pro. In a Free-only release, the feature is not offered. |
| Failed | The provider returned an unexpected error or response | Read the warning, retry if appropriate, and never assume the topic is clear. |

An overall report can be **partial** and still be useful. In the current code,
it means at least one module is available while another module is `failed` or
`temporarily_unavailable`. `no_data`, `outside_coverage`, and `not_entitled`
stay visible but do not by themselves make the overall report partial.

## How to get the best results

1. **Choose the right point.** Use the planned entrance, project centroid, or another point that you can explain later. Keep a note of why it was chosen.
2. **Start small.** Use 0.25 or 0.5 mile for a focused site question. Use 1, 2, or 5 miles when surrounding drainage, facilities, bridges, traffic, or projects may matter.
3. **Use a second view when needed.** A narrow report and a wider report can be easier to understand than one broad report.
4. **Read the evidence, not only the headline.** For every important item, review the source date, retrieval time, unit, distance, coverage note, source link, and disclaimer.
5. **Treat partial reports honestly.** They are a list of available evidence plus a list of work still needed. They are never complete site clearance.
6. **Refresh before decisions.** Refresh before a client meeting, submittal, purchase decision, or field visit when live conditions or source records may have changed. Keep the earlier snapshot for comparison.
7. **Verify with the right people.** Confirm important findings with current agency records, field visits, surveys, permits, and qualified civil, geotechnical, environmental, and legal professionals.
8. **Prepare for offline work.** While connected, open a completed report and choose Save offline before travelling. You can read it offline but cannot start a new scan or refresh it without internet access.
9. **Use exports carefully.** Keep the PDF with its source appendix. In GIS or spreadsheets, preserve source fields and do not turn a map point into a claimed boundary.

## Recommended roadmap — not delivery promises

These are product recommendations, not committed features or dates. Every item needs design, data-source, privacy, security, and professional-review approval before release.

### Now — release-quality improvements

The engineering work for the first five items is implemented in the repository. Production validation, source approval, the full golden matrix, and professional review remain release gates; see [implementation status](../release/implementation-status.md).

| Recommendation | Why it matters | Safe delivery condition |
| --- | --- | --- |
| Retain clipped NLCD map evidence | Lets offline reports show the land-cover map evidence used by the snapshot | Implemented; production artifact storage, PDF rendering, and offline delivery still require deployed validation. |
| Split NWS caches by data type | Lets alerts refresh quickly while stable point metadata is reused longer | Implemented and covered by deterministic cache-duration tests. |
| Schedule Florida roadway imports | Makes Florida roadway context more dependable than live-only calls | Importer and weekly Azure job are implemented; the first production import remains external. |
| Pin and monitor DC source contracts | Prevents renamed or changed layers from quietly changing results | Pinned registry and schema-change isolation are implemented; source/legal approval remains external. |
| Monitor all pilot schemas | Detects Socrata and ArcGIS changes early | Versioned registry, safe fields, persistent checks, and alerting are implemented. |
| Complete quality review | Confirms the product works across real locations and user needs | Remaining: deployed 18-site, manual accessibility, load, security, and professional review. |

### Next — stronger user workflow

| Recommendation | User benefit | Guardrail |
| --- | --- | --- |
| Compare report snapshots | Shows facts and dates that changed after Refresh | Compare source facts only; do not calculate a universal risk score. |
| Save map-layer presets | Quickly switches between drainage, environment, or local-review views | Keep every layer labeled with its source, date, and limitation. |
| Add project notes and checklists | Records follow-up tasks and field questions | Keep user notes separate from source observations and evidence. |
| Source-change notifications | Warns when a source version or local layer changes | Notify about a source change, not an inferred site risk. |
| Configurable PDF cover pages | Improves client-ready presentation | Preserve the same immutable observations, evidence metadata, and disclaimers in every format. |
| Guided “what to verify next” checklist | Helps new users take practical next steps | Use fixed, source-specific prompts; do not write engineering conclusions. |

### Later — carefully governed expansion

| Recommendation | Potential value | Required protection |
| --- | --- | --- |
| Organization workspaces | Supports firms with several users and projects | Add roles, audit history, sharing controls, retention rules, and privacy review. |
| Controlled client sharing | Lets a consultant share a read-only report | Use expiring access, a clear snapshot date, and visible limitations. |
| More approved jurisdiction packs | Makes the app useful in more U.S. locations | Review every source's license, attribution, coverage, schema, and refresh policy. |
| Parcel or polygon input | Represents a large proposed site more closely | Require legal, privacy, performance, and survey-boundary review; never call an uploaded shape a legal boundary. |
| More U.S. public data | Can add useful local context | Add only authoritative U.S. sources after quality, commercial-use, attribution, security, and privacy checks. |

## What the app should not do

Civil Site Intelligence should not claim to provide any of the following without major methodology, licensing, and professional/legal review:

- A universal site-risk score.
- AI-written engineering conclusions.
- Bearing-capacity, foundation, cut/fill, or design recommendations.
- Flood determinations or regulatory/compliance decisions.
- Ownership claims or survey-grade parcel boundaries.
- Unreviewed foreign or global public-data sources.

These limits make the product more trustworthy: users can see what the data says, what it does not say, and what requires independent verification.

## Related documents

- [Documentation index](../README.md) — map of authoritative project documents.
- [Repository README](../../README.md) — technical overview and quick start.
- [Product requirements](requirements.md) — implemented requirements and user flows.
- [Implementation status](../release/implementation-status.md) — verified beta work and remaining release gates.
- [Privacy policy](../legal/privacy-policy.md) — review-ready data-handling policy.
- [Terms draft](../legal/terms-of-use-draft.md) — commercial terms and product boundary.
- [Support page](../legal/support.md) — account, billing, report, and source-help procedures.
- [Account data controls](../legal/account-data.md) — export, offline cleanup, and deletion guidance.
