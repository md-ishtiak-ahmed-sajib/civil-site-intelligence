# Golden-site provider matrix

Pin exact report JSON, source retrieval timestamps, and reviewer notes for at least these representative sites. Numeric values may change with authoritative source updates; investigate changes instead of blindly updating snapshots.

| Scenario | Representative point | Primary review |
| --- | --- | --- |
| Coastal SFHA | 29.3000, -94.7900 | FEMA zone/SFHA and coastline behavior |
| Riverine site | 38.6200, -90.1800 | Flood feature and hydrography proximity |
| Inland mapped | 39.7392, -104.9903 | FEMA mapped result and terrain |
| FEMA coverage gap | 64.8378, -147.7164 | Honest source-specific coverage |
| Rural multi-map soil | 41.5000, -93.8000 | NRCS map units/components |
| Dense urban soil gap | 40.7580, -73.9855 | `no_data` versus source outage |
| High relief | 39.5501, -105.7821 | Terrain sampling and slope approximation |
| Flat terrain | 30.3322, -81.6557 | Small relief and precision note |
| State border | 39.0997, -94.5786 | Boundary query consistency |
| EPA facility cluster | 29.7604, -95.3698 | ECHO facilities and indicators |
| Bridge dense | 40.7128, -74.0060 | Normalized NBI/SNBI distances/fields |
| Territory | 18.2208, -66.5901 | Per-provider Puerto Rico coverage |

For every site record the six module statuses, evidence URLs/checksums, datum/resolution, units, source-effective dates, and any deterministic flags. Include one injected timeout, malformed response, rate limit, schema change, total outage, duplicate delivery, and repeated refresh case in each release candidate run.

