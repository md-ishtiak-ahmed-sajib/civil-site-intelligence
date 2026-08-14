# Civil Site Intelligence code-signing policy

- **Owner and release approver:** Md Ishtiak Ahmed Sajib, operating as
  Sajib-Civil-Engineer-BD
- **Policy version:** 1.0
- **Last reviewed:** August 15, 2026

## 1. Approved production channel

The only approved production distribution path is the Civil Site Intelligence
PWA packaged as MSIX through PWABuilder and submitted through Microsoft Partner
Center. Microsoft Store certification and signing are authoritative for this
channel. Microsoft re-signs an accepted MSIX package; a commercial signing
certificate is not required for Store-only distribution.

Direct-download MSIX, MSI/EXE, enterprise sideload, and unpackaged distribution
are disabled unless the owner approves a separate documented release path and
updates this policy first.

## 2. Approved product identity

Every PWABuilder Windows submission must use exactly:

| Manifest field | Approved value |
| --- | --- |
| `Package/Identity/Name` | `Sajib-Civil-Engineer-BD.CivilSiteIntelligence` |
| `Package/Identity/Publisher` | `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13` |
| `Package/Properties/PublisherDisplayName` | `Sajib-Civil-Engineer-BD` |
| Store ID | `9PGHVHW7RJ1Z` |

The public Store URLs are:

- `https://apps.microsoft.com/detail/9PGHVHW7RJ1Z`
- `ms-windows-store://pdp/?productid=9PGHVHW7RJ1Z`

Package Family Name, Package SID, and MSA app ID are deliberately not stored in
the public repository. Obtain them from Partner Center only if a platform task
specifically requires them.

## 3. Development and test signing

A PWABuilder-generated or self-signed development certificate may be used only
to install and test a local package on a controlled Windows device. Test
certificates must not be represented as production trust, uploaded to a public
download location, or distributed to customers. Test packages must be clearly
identified and kept separate from Partner Center submission artifacts.

The manifest publisher of a locally signed test package must still be checked
against the intended test certificate subject. Certificate trust installed on
a test device must be removed when it is no longer required.

## 4. Key and secret handling

- Never commit a private key, PFX, P12, PVK, PEM private key, signing password,
  client secret, access token, or signing-service credential.
- Do not print secret values, complete certificate exports, authorization
  headers, or signing tokens to CI logs.
- Store any future signing credential in an approved HSM or managed signing
  service. Use protected deployment environments and short-lived identity.
- Ordinary repository variables may contain only non-secret public identity
  values. Production secrets belong in Key Vault or the CI secret store.
- No contributor may copy signing material into a package, source archive,
  support bundle, report artifact, or developer `.env` committed to Git.

## 5. Reproducible release record

Before Partner Center upload, record privately:

1. Git commit and release version;
2. clean-working-tree confirmation and locked dependency state;
3. stable HTTPS PWA origin and manifest `id`, `start_url`, and `scope`;
4. PWABuilder version/options and the approved manifest identity;
5. SHA-256 checksums for every uploaded package/archive;
6. build/test, Lighthouse/PWABuilder, optional WACK, install/upgrade/uninstall,
   offline, accessibility, billing, deletion, and export results;
7. package upload time, Partner Center submission ID, certification result, and
   publisher approval; and
8. the source, effective date, and approval of privacy/terms/support URLs.

Do not alter an artifact after its checksum is recorded. If any content changes,
rebuild and record a new artifact and checksum.

## 6. Signature and package verification

For local test packages, verify the signature and certificate chain on the test
machine before installation. For a certified Store release, install through the
Store or approved flight/direct link and verify the displayed publisher,
package identity, version, launch behavior, and update path. Partner Center's
certification record is the production signing evidence.

## 7. Non-Store exception

Any future non-Store distribution requires a written threat/risk review,
current Microsoft eligibility check, customer update/revocation design, and a
trusted signing option such as an eligible managed signing service or an OV
certificate issued by a recognized CA. Self-signed certificates are never
approved for public distribution. Timestamp production signatures when the
chosen signing method supports it.

## 8. Compromise response

On suspected credential, certificate, or release-pipeline compromise:

1. stop all uploads and publishing immediately;
2. disable or revoke the affected credential and rotate related secrets;
3. quarantine packages and invalidate release links under publisher control;
4. preserve logs and document the affected identities, versions, and timeframe;
5. notify Microsoft/CA/service-provider support and affected customers when
   required;
6. rebuild from a verified clean commit and dependency set; and
7. resume only after the owner records incident closure and release approval.

## 9. Review cadence

Review this policy before every Store submission, after any identity or channel
change, and at least annually. Recheck current Microsoft Store and code-signing
documentation rather than relying on historical certificate pricing,
eligibility, WACK status, or signing-service names.
