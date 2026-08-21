# Golden-site release matrix

These fixed points cover all 15 modules, every local pilot, geographic extremes, and honest provider-specific coverage. Store verified report JSON, source retrieval times, dataset versions, checksums, screenshots, PDF checksums, and reviewer notes for each release candidate. Numeric source values may change; investigate changes instead of automatically replacing expected results.

| # | Scenario | WGS84 point | Radius | Primary review |
| --- | --- | --- | --- | --- |
| 1 | Coastal SFHA, Galveston TX | `29.3000, -94.7900` | 1 mi | FEMA zone/SFHA, coastline, wetlands, land cover |
| 2 | Riverine, St. Louis MO | `38.6200, -90.1800` | 2 mi | FEMA feature and hydrography proximity |
| 3 | Inland mapped, Denver CO | `39.7392, -104.9903` | 1 mi | FEMA, terrain, climate, seismicity |
| 4 | FEMA coverage variation, Fairbanks AK | `64.8378, -147.7164` | 1 mi | Honest per-source legacy/outside-coverage statuses |
| 5 | Rural multi-map-unit soils, Iowa | `41.5000, -93.8000` | 0.5 mi | NRCS map units/components and land cover |
| 6 | High relief, Summit County CO | `39.5501, -105.7821` | 1 mi | Terrain sampling and approximate slope |
| 7 | Flat terrain, Jacksonville FL | `30.3322, -81.6557` | 1 mi | Small relief, precision, Florida imported roadway data |
| 8 | State border, Kansas City MO/KS | `39.0997, -94.5786` | 2 mi | Boundary and cross-state source consistency |
| 9 | EPA facility cluster, Houston TX | `29.7604, -95.3698` | 5 mi | ECHO, AirNow U.S. filter, TxDOT pack |
| 10 | NYC pilot and urban soil gap | `40.7580, -73.9855` | 1 mi | All NYC subsources, bridge density, `no_data` distinction |
| 11 | Chicago pilot | `41.8781, -87.6298` | 1 mi | Zoning, permits, violations, traffic, moratoriums |
| 12 | Washington, DC pilot | `38.9072, -77.0369` | 1 mi | All seven pinned DC contracts and schema checks |
| 13 | Texas pilot, Austin | `30.2672, -97.7431` | 2 mi | TxDOT roadway inventory and planned projects |
| 14 | California pilot, Sacramento | `38.5816, -121.4944` | 1 mi | Zoning, general plan, Caltrans AADT |
| 15 | Florida pilot, Miami | `25.7617, -80.1918` | 2 mi | Weekly RCI snapshot and live monitoring stations |
| 16 | Hawaii | `21.3099, -157.8581` | 1 mi | Provider-specific coverage and legacy land-cover year |
| 17 | Puerto Rico | `18.4655, -66.1057` | 1 mi | Territory coverage and legacy land-cover year |
| 18 | Guam | `13.4443, 144.7937` | 1 mi | U.S. eligibility with honest `outside_coverage` modules |

For every site record all 15 module statuses, subsource statuses, units, geometries, context radii, evidence URLs, dataset/schema versions, source-effective and observed times, response/artifact checksums, and deterministic flags. The PDF, CSV, GeoJSON, interactive report, and offline copy must reference the same immutable snapshot.

## Required injected cases

- One provider timeout, 429 response, 5xx response, malformed JSON, schema mismatch, and total outage.
- Duplicate queue delivery, repeated create/refresh idempotency key, and module retry.
- Free and Pro entitlement, wrong-price rejection, seven-day `past_due` grace and expiry, payment recovery, period-end cancellation, webhook replay, and out-of-order webhook delivery.
- Account deletion with successful immediate Stripe cancellation plus cancellation/cleanup failure and safe retry.
- More than 100 local results, malformed geometry, deleted layer, and source-year rollover.
- Offline launch, missing or corrupt artifact, static-map checksum parity, offline-copy deletion, logout cleanup, service-worker update, and online recovery.
- Toronto (`43.6532, -79.3832`) and London (`51.5074, -0.1278`) rejection before report creation or quota use.

## Review record

For every run, compare snapshot IDs and SHA-256 values across the interactive report, static map, evidence artifacts, PDF, CSV, GeoJSON, and offline copy. Record p95 orchestration time, hard-failure rate, and PDF success rate for the release candidate.

Do not mark a release candidate approved until automated checks pass and a civil/environmental reviewer signs the labels, source-native flags, and disclaimers in [PROFESSIONAL_REVIEW.md](PROFESSIONAL_REVIEW.md).
