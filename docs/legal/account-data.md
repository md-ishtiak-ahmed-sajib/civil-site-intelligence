# Civil Site Intelligence account data controls

> **Review-ready account-data page.** The production retention periods and
> deletion procedure require final legal and operational approval before this
> page is published.

Civil Site Intelligence gives signed-in users controls for exporting and
deleting their application data. Open the [Account page](/app/account) after
signing in to use these controls.

## Export your data

Select **Export my data** to download a JSON copy of projects, immutable report
snapshots, evidence metadata, and account-plan metadata. Separately downloaded
PDF, CSV, and GeoJSON files remain on the device until the user removes them.

## Remove offline copies

Select **Clear offline data** to remove saved report and evidence copies from
IndexedDB on the current device without deleting cloud reports. A device that
never reconnects cannot be erased remotely.

## Delete your account

Select **Delete account** and confirm the warning. The service removes active
application projects, reports, evidence metadata, stored exports, branding,
entitlement metadata, and offline copies on the current device. If Stripe is
enabled in a later release and the account has an active subscription, the
service first cancels it immediately; this ends Pro access and forfeits any
remaining paid period.

A Stripe-linked account is not deleted while subscription cancellation is
inactive or unavailable. This prevents application deletion from leaving a
subscription running without an account record.

If required subscription cancellation or cleanup fails, deletion stops safely
and can be retried. Contact support if a retry continues to fail. Applicable
payment and recovery systems may retain records for the legally approved
periods described in the [privacy policy](/privacy).

## Request help

For access, correction, portability, restriction, objection, appeal, or a
deletion problem, use the [support page](/support). Identity verification may
be required before a request is completed.
