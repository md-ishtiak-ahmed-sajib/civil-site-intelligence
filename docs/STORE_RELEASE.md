# Microsoft Store / PWABuilder release checklist

## Identity first

- Verify the **Civil Site Intelligence** reservation status and expiration in Partner Center now; a reservation is not trademark clearance.
- Verify whether the Partner Center account must be a company account for the public publisher name `Sajib-Civil-Engineer-BD`; complete any required verification or account conversion before submission.
- Use Package/Identity/Name `Sajib-Civil-Engineer-BD.CivilSiteIntelligence`, Package/Identity/Publisher `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13`, and PublisherDisplayName `Sajib-Civil-Engineer-BD` exactly.
- Use Store ID `9PGHVHW7RJ1Z`; do not commit Package Family Name, Package SID, MSA app ID, certification credentials, or other private Partner Center identifiers.
- Use the stable production HTTPS origin before packaging. Keep manifest `id`, `start_url`, and `scope` stable.
- Follow the repository [code-signing policy](../code_signing_policy.md). Microsoft Store signs the certified package; no production PFX belongs in this repository or ordinary CI.

## Submission

- Free Store download; United States initial market.
- Productivity primary category; Business secondary category when offered.
- Generate the Windows package with PWABuilder and bind it to the reserved Partner Center identity.
- Let Microsoft Store sign the certified MSIX for Store-only distribution.
- Supply privacy policy, terms, support URL/email, IARC responses, subscription disclosure, complete icon set, feature description, and at least four current screenshots.
- Complete the remaining bracketed fields in `STORE_SUBMISSION_DRAFT.md`, the canonical root `Privacy.md`, and `TERMS_DRAFT.md`; host the approved legal pages on the stable production origin and inject their URLs into the PWA build.
- Provide a certification test identity and notes covering login, two Free runs, Stripe being optional, online source dependency, location handling, cached-report behavior, and the preliminary-screening limitation.

## Certification evidence

Run and retain results for:

1. PWABuilder manifest/service-worker/security checks and Lighthouse accessibility/PWA checks.
2. Optional local Windows App Certification Kit preflight. Microsoft now marks WACK as deprecated; Partner Center preprocessing and certification are authoritative.
3. Fresh MSIX install, launch, upgrade, protocol/shortcut launch, offline launch, update prompt, and uninstall on supported Windows 10 and 11 builds.
4. Keyboard-only navigation, screen reader, Windows high contrast, dark theme, and 200% zoom.
5. Free/Pro entitlement tests, wrong-price rejection, seven-day payment grace/recovery, cancellation, replay/out-of-order webhooks, retry-safe account deletion, provider degradation, and snapshot-identical map/PDF/exports/offline copies.

Publish the first certified submission as hidden/direct-link only. Enable public discoverability after the seven-day production soak has no unresolved authentication, billing, privacy deletion, provider degradation, monitoring, or PDF defects.

Ordinary hosted PWA releases do not require a new Store package. Manifest identity/scope/start URL/icon/capability or package metadata changes do.

The complete command sequence and current Microsoft references are in [info.md](../info.md).
