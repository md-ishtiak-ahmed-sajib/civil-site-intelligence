# Civil Site Intelligence web app

This folder contains the React, TypeScript, Fluent UI, Azure Maps, and PWA client for Civil Site Intelligence.

Use the [local development guide](../../docs/engineering/local-development.md) for the supported setup. From the repository root, run `pnpm dev` and open `http://localhost:5173/app` while the API is running at `http://localhost:5187`.

The client receives all provider data through the authenticated API. Provider keys must never be added to Vite variables or browser code. Public browser configuration is limited to the API URL, Entra identifiers, Azure Maps client ID, and hosted privacy/terms/support URLs.

Useful checks from the repository root:

```powershell
pnpm lint
pnpm test
pnpm build
pnpm test:e2e
pnpm contracts:generate
```

Completed report snapshots and their referenced evidence files can be saved to IndexedDB. New reports, refreshes, retries, and downloads remain disabled when offline. Service-worker updates require user confirmation.

See the [feature guide](../../docs/product/features.md), [implementation status](../../docs/release/implementation-status.md), and [privacy policy](../../docs/legal/privacy-policy.md) for product boundaries.
