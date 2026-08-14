# Civil Site Intelligence privacy policy — working draft

> Not approved for publication. The product owner and qualified counsel must replace bracketed values, confirm jurisdiction-specific rights and retention periods, and approve this document before it is hosted at the production privacy URL.

**Effective date:** `[DATE]`  
**Operator:** `[LEGAL ENTITY, ADDRESS, COUNTRY]`  
**Contact:** `[PRIVACY EMAIL AND SUPPORT URL]`

Civil Site Intelligence processes account identifiers, authentication details supplied by the identity provider, project names, addresses or coordinates selected by the user, report snapshots, source evidence metadata, optional company branding, product usage and diagnostic events, and Stripe customer/subscription status. Full payment-card details are handled by Stripe and are not stored by Civil Site Intelligence.

We use this information to authenticate users; create, store, export, and synchronize site-screening reports; enforce plan limits; provide offline-copy metadata; process subscriptions; prevent abuse; diagnose failures; secure the service; and meet legal obligations. Public government-source responses are normalized into observations, evidence metadata, and checksums. Original payloads are retained only where source terms and product operations permit.

To create a report, the selected coordinates/radius and necessary request metadata may be sent to authoritative U.S. public sources: U.S. Census Bureau; FEMA; NOAA National Weather Service and NCEI; USDA NRCS; USGS elevation, hydrography, water, earthquake, NWI-hosting, and MRLC services; U.S. EPA ECHO and AirNow; U.S. DOE NREL; FHWA-derived local storage; configured NYC, Chicago, Washington DC, Texas, California, and Florida official portals; and Data.gov for metadata-only discovery. Sources receive only what their documented query requires. Billing and application infrastructure may use Microsoft Azure, Microsoft Entra, and Stripe as described below. `[COUNSEL: CONFIRM PROCESSOR/SUBPROCESSOR WORDING AND LINKS.]`

The service uses Microsoft Azure for application hosting, identity, database, storage, queues, mapping, and monitoring; Stripe for subscription billing; and identified U.S. government services to generate report evidence. `[LIST ANY ADDITIONAL PROCESSORS, LOCATIONS, AND TRANSFER MECHANISMS AFTER PRODUCTION CONFIGURATION.]`

Cloud projects and report artifacts remain available until the user deletes them or the account, subject to `[BACKUP/LEGAL RETENTION PERIOD]`. Billing and security records may be retained for `[PERIOD/LEGAL BASIS]`. Selected offline reports are stored in IndexedDB on each device. Signing out or deleting the account clears copies on that device; the service cannot remotely erase a device that never reconnects.

Users can export their application data and request deletion from Account. Deletion removes application projects, reports, evidence metadata, entitlements, branding, and stored exports after required retention windows. Stripe may retain billing records under its own legal obligations. Requests concerning access, correction, deletion, restriction, portability, objection, or appeal can be sent to `[PRIVACY EMAIL]`. Identity verification may be required.

We apply tenant-scoped authorization, encryption in transit, managed identities, private artifact storage, secret isolation, webhook signature verification, and security monitoring. No internet service can guarantee absolute security. The product is intended for professional users and is not directed to children under `[AGE/JURISDICTION]`.

Material changes will be posted at the privacy URL with a revised effective date and any legally required notice. Questions or complaints may be sent to `[PRIVACY EMAIL]`; applicable regulator details are `[IF REQUIRED]`.
