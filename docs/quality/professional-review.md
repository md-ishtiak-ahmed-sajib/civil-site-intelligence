# Civil and environmental interpretation review

Status: **required before closed beta; not yet signed**.

The qualified reviewer must examine the current golden-site reports and confirm that the application reports source facts without creating an engineering or regulatory conclusion.

## Review checklist

- [ ] FEMA labels do not claim a flood determination or absence of flood risk.
- [ ] Terrain labels do not imply survey accuracy, grading quantities, or design slope.
- [ ] NRCS labels do not imply bearing capacity, foundation suitability, or a geotechnical recommendation.
- [ ] Water and wetlands labels do not establish jurisdiction, boundaries, or permit requirements.
- [ ] EPA/AirNow labels do not determine contamination, compliance, exposure, or regulatory air quality.
- [ ] Bridge and traffic labels do not determine structural adequacy, roadway capacity, or access approval.
- [ ] Climate and seismicity labels are context only, not design rainfall, code values, or seismic hazard.
- [ ] Zoning, permit, violation, planning, and project records do not infer compliance or ownership.
- [ ] FEMA SFHA, NRCS hydric/group-D, EPA ECHO formal-action, FHWA condition,
      NWS alert, AirNow category, and NWI-intersection attention rules repeat or
      directly classify source fields without becoming clearance or risk claims.
- [ ] The terrain attention rule is clearly identified as a derived screening
      rule based on sampled public elevations, uses the documented threshold,
      and does not imply survey or design slope.
- [ ] UI wording does not call every attention rule “source-native” while a
      derived terrain rule is enabled.
- [ ] `no_data`, `outside_coverage`, `temporarily_unavailable`, `not_entitled`, and `failed` cannot be read as “no risk.”
- [ ] PDF, UI, offline, CSV, and GeoJSON disclaimers are consistent.

## Sign-off

- Reviewer name and qualification: `<release record>`
- Review date: `<release record>`
- Release commit: `<release record>`
- Findings/corrections: `<release record>`
- Approved for closed beta: `Yes / No`

Do not commit private reviewer contact details or signatures to the public product repository.
