# Microsoft Store / PWABuilder release checklist

## Identity first

- Verify the **Civil Site Intelligence** reservation status and expiration in Partner Center now; a reservation is not trademark clearance.
- Record Package/Identity/Name, Publisher ID, and publisher display name in the private release record.
- Use the stable production HTTPS origin before packaging. Keep manifest `id`, `start_url`, and `scope` stable.

## Submission

- Free Store download; United States initial market.
- Productivity primary category; Business secondary category when offered.
- Generate the Windows package with PWABuilder and bind it to the reserved Partner Center identity.
- Let Microsoft Store sign the certified MSIX for Store-only distribution.
- Supply privacy policy, terms, support URL/email, IARC responses, subscription disclosure, complete icon set, feature description, and at least four current screenshots.
- Complete the bracketed owner/counsel fields in `STORE_SUBMISSION_DRAFT.md`, `PRIVACY_POLICY_DRAFT.md`, and `TERMS_DRAFT.md`; host the approved legal pages on the stable production origin and inject their URLs into the PWA build.
- Provide a certification test identity and notes covering login, two Free runs, Stripe being optional, online source dependency, location handling, cached-report behavior, and the preliminary-screening limitation.

## Certification evidence

Run and retain results for:

1. PWABuilder manifest/service-worker/security checks and Lighthouse accessibility/PWA checks.
2. Windows App Certification Kit.
3. Fresh MSIX install, launch, upgrade, protocol/shortcut launch, offline launch, update prompt, and uninstall on supported Windows 10 and 11 builds.
4. Keyboard-only navigation, screen reader, Windows high contrast, dark theme, and 200% zoom.
5. Free/Pro entitlement tests, payment failure/cancellation/webhook replay, account deletion, provider degradation, and snapshot-identical PDF/exports.

Publish the first certified submission as hidden/direct-link only. Enable public discoverability after the seven-day production soak has no unresolved authentication, billing, privacy deletion, provider degradation, monitoring, or PDF defects.

Ordinary hosted PWA releases do not require a new Store package. Manifest identity/scope/start URL/icon/capability or package metadata changes do.
