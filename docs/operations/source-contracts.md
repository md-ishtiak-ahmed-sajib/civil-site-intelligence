# U.S. source-contract register

The canonical runtime registry is `UsSourceContractCatalog.Version = us-source-contract-v1`. It contains the approved U.S. pilot endpoints, public dataset IDs, point/radius behavior, source years, pinned Washington, DC item IDs, per-source output-field allowlists, expected geometry fields, and attribution. The deployed database holds the reviewed schema checksum and approval state for each source.

## Runtime rules

- Socrata and ArcGIS metadata are checked before records are normalized.
- Only fields explicitly listed for that exact source can be returned. Ownership, applicant, contact, telephone, and email fields are also denied as a second safety check.
- A checksum mismatch changes the subsource to `temporarily_unavailable`; the endpoint or schema is never accepted automatically.
- The weekly source monitor records a first observation as `pending_approval`, not `approved`. A reviewer must deliberately approve its endpoint, fields, geometry, attribution, year, and checksum.
- DC item IDs, service URLs, layers, and source years are pinned. OGC Records discovery is for review only and cannot switch the production layer.
- Data.gov results are discovery links only and never become site evidence.

## Production approval procedure

1. Confirm the endpoint belongs to the named government publisher.
2. Review terms, commercial use, attribution, redistribution, privacy, and rate limits.
3. Run the metadata and golden-site probes.
4. Review the exact safe-field mapping and geometry behavior.
5. Record the approved schema checksum and dataset year, then change its database status from `pending_approval` to `approved` through a restricted operator procedure.
6. Enable the source only after product, technical, and legal approval.
7. When an alert fires, keep the source unavailable until the changed contract is reviewed and deliberately re-pinned.

The FDOT importer follows the same rule. Its first reviewed run must use `--approve-schema`; scheduled weekly runs never use that flag and stop safely if the official schema changes.

Provider approval evidence and reviewer names belong in the restricted release record, not in Git when they contain personal credentials or private correspondence.
