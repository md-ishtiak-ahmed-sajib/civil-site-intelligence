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

Do not mark a release candidate approved until automated checks pass and a civil/environmental reviewer signs the labels, source-native flags, and disclaimers in [professional review](professional-review.md).

## Beta execution record — August 27, 2026

The owner explicitly approved transmission of these 18 coordinates to the
private beta and its approved U.S. providers. Exactly 18 full reports were
created. Nine completed and nine were partial. This run is diagnostic evidence,
not release approval; export/offline parity, load targets, injected failures,
and professional review still require separate validation.

| # | Report | Overall result | Local Context |
| --- | --- | --- | --- |
| 1 | `da030bbf` | Partial | `temporarily_unavailable` |
| 2 | `3e3ed816` | Complete | `outside_coverage` |
| 3 | `f906f1ba` | Complete | `outside_coverage` |
| 4 | `14d47b7f` | Complete | `outside_coverage` |
| 5 | `b86fe49e` | Complete | `outside_coverage` |
| 6 | `2ef656b6` | Complete | `outside_coverage` |
| 7 | `7268dfa1` | Partial | `failed` |
| 8 | `98a74a9a` | Complete | `outside_coverage` |
| 9 | `072bf144` | Partial | `temporarily_unavailable` |
| 10 | `da62dee5` | Partial | `temporarily_unavailable` |
| 11 | `3761930c` | Partial | `failed` |
| 12 | `261b5650` | Partial | `temporarily_unavailable` |
| 13 | `a8581fa7` | Partial | `temporarily_unavailable` |
| 14 | `e37031d9` | Partial | `temporarily_unavailable` |
| 15 | `dc55d715` | Partial | `failed` |
| 16 | `d1a2ef36` | Complete | `outside_coverage` |
| 17 | `3fa74a57` | Complete | `outside_coverage` |
| 18 | `ce3b9f77` | Complete | `outside_coverage` |

| Module | Status totals |
| --- | --- |
| Flood | 17 `available`; 1 `no_data` |
| Terrain | 18 `available` |
| Soils | 18 `available` |
| Water | 18 `available` |
| Environment | 16 `available`; 2 `no_data` |
| Transportation | 18 `no_data` |
| Jurisdiction | 18 `available` |
| Conditions | 18 `available` |
| Climate | 18 `available` |
| Seismicity | 18 `available` |
| Air Quality | 15 `available`; 3 `no_data` |
| Solar Resource | 18 `available` |
| Wetlands | 18 `no_data` |
| Land Cover | 17 `available`; 1 `outside_coverage` |
| Local Context | 6 `temporarily_unavailable`; 3 `failed`; 9 `outside_coverage` |

The run confirmed that owner-only Developer Beta Pro remained active: all
entitled national Pro providers were invoked. It also revealed three release
defects that must be corrected and retested:

1. FHWA packed longitudes were parsed with the wrong degree factor during the
   2025 import, placing bridges outside the United States and causing all 18
   Transportation modules to return `no_data`.
2. NWI requested obsolete unqualified output field names. The official service
   returned an ArcGIS error document, which the adapter incorrectly treated as
   zero features.
3. Exceptions from individual Local Context subsources could escape the
   composite provider. TxDOT's two pinned endpoints also returned an official
   `Service ... not started` error during the audit. They must not be replaced
   or approved automatically.

Repository fixes for coordinate parsing, qualified NWI fields/error detection,
and per-subsource failure isolation passed local regression tests and the full
pull-request CI/security suite. They were deployed from digest-pinned images.

The corrected atomic FHWA import activated 623,173 usable 2025 records and
skipped 1,020 rows without required identity/coordinates. A quota-free immutable
retry derived Houston report `8fc5b740` from the historical report `78ac66e6`;
Transportation became `available` and returned 10 nearby bridges. The original
report remains unchanged. A second quota-free retry derived Houston report
`f0c6b9e0` from `8fc5b740`; Wetlands became `available` and stored nine mapped
NWI feature records with response checksum
`097b2ef2f27643b8cedc15eb3e027948ad9906c0b36eb9a72f9e9ce8752e5c28`.
The original reports remain unchanged.

That live retry also found that NWI's separate count response reported eight
while its feature response returned nine. The regression fix now reports at
least the number of feature records stored in the snapshot and adds a warning
when the live responses differ. It passed the full pull-request CI/security
suite and is deployed in digest-pinned API and worker revision `0000006`.

## Post-fix beta execution record — August 29, 2026

The owner authorized exactly 18 additional reports using the same matrix. Nine
completed and nine were partial. Every partial result retained usable national
evidence and was caused by an isolated unavailable Local Context pilot source.
Toronto was then rejected before report creation; usage remained unchanged.

| # | Report | Overall result | Local Context |
| --- | --- | --- | --- |
| 1 | `2befe67e` | Partial | `temporarily_unavailable` |
| 2 | `3a1e45ac` | Complete | `outside_coverage` |
| 3 | `57c4f03e` | Complete | `outside_coverage` |
| 4 | `5c7961bf` | Complete | `outside_coverage` |
| 5 | `8c470e99` | Complete | `outside_coverage` |
| 6 | `b1525663` | Complete | `outside_coverage` |
| 7 | `23b6399c` | Partial | `temporarily_unavailable` |
| 8 | `8fa19525` | Complete | `outside_coverage` |
| 9 | `1cfefeb5` | Partial | `temporarily_unavailable` |
| 10 | `4c8a1b1b` | Partial | `temporarily_unavailable` |
| 11 | `a162eb63` | Partial | `temporarily_unavailable` |
| 12 | `239b55bb` | Partial | `temporarily_unavailable` |
| 13 | `805c7b56` | Partial | `temporarily_unavailable` |
| 14 | `b45a1c52` | Partial | `temporarily_unavailable` |
| 15 | `ea0e297c` | Partial | `temporarily_unavailable` |
| 16 | `87930aa4` | Complete | `outside_coverage` |
| 17 | `bc4e5f4d` | Complete | `outside_coverage` |
| 18 | `eb9ffc25` | Complete | `outside_coverage` |

| Module | Status totals |
| --- | --- |
| Flood | 17 `available`; 1 `no_data` |
| Terrain | 18 `available` |
| Soils | 18 `available` |
| Water | 18 `available` |
| Environment | 16 `available`; 2 `no_data` |
| Transportation | 13 `available`; 5 `no_data` |
| Jurisdiction | 18 `available` |
| Conditions | 18 `available` |
| Climate | 18 `available` |
| Seismicity | 18 `available` |
| Air Quality | 15 `available`; 3 `no_data` |
| Solar Resource | 18 `available` |
| Wetlands | 18 `no_data` from obsolete pre-fix cache entries |
| Land Cover | 17 `available`; 1 `outside_coverage` |
| Local Context | 9 `temporarily_unavailable`; 9 `outside_coverage` |

This run verifies the corrected FHWA import: Transportation changed from 18
`no_data` in the diagnostic run to 13 `available` and five legitimate
`no_data`. It also exposed a cache-versioning gap. Wetlands selected 30-day
result-cache entries created before the deployed NWI parser fix, including the
Houston cache entry whose retrieval time preceded that fix. The adapter's
targeted immutable retry remains valid evidence; the full-run entries are also
immutable evidence of the cache-selection defect.

PR #25 assigns Wetlands result cache schema revision 2 while preserving other
provider caches. After transfer to the private `Sajib-Civil-Engineer-BD`
organization, all 14 required CI/security checks passed, the change merged, and
digest-pinned API and worker revision `0000008` was deployed. A newly authorized
Wetlands snapshot is still required for live acceptance; the 18 historical
matrix snapshots remain immutable. Local Context contracts also remain
unavailable pending deliberate source review. This execution record is
diagnostic evidence, not release approval.
