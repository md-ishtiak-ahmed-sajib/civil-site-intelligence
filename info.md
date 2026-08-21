# Civil Site Intelligence — build, run, test, and publish

This guide shows one recommended way to run and test Civil Site Intelligence on a Windows PC. It also explains how to prepare the app for the Microsoft Store.

The recommended local setup uses SQLite, the built-in development sign-in, the worker inside the API, and the built-in PDF generator. You do not need Azure, Stripe, Docker, PostgreSQL, or paid-provider keys for basic Free-plan testing.

Civil Site Intelligence provides preliminary site screening only. It is not a survey, engineering design, flood determination, regulatory decision, or professional advice.

## 1. Install the required tools

Use Windows 10 or 11 with PowerShell. Install:

- [Git](https://git-scm.com/download/win)
- [Node.js](https://nodejs.org/) version 24 or newer
- [pnpm](https://pnpm.io/installation) version 11 or newer
- [.NET SDK](https://dotnet.microsoft.com/download) version 10
- [Microsoft Edge](https://www.microsoft.com/edge)

Check the installed versions in PowerShell:

```powershell
git --version
node --version
pnpm --version
dotnet --version
```

## 2. Prepare the project once

Open PowerShell and go to the project folder:

```powershell
Set-Location "D:\Project\Civil Site Intelligence"
```

Install the locked JavaScript packages and restore the .NET projects:

```powershell
pnpm install --frozen-lockfile
dotnet restore CivilSiteIntelligence.slnx
dotnet tool restore
```

Run these setup commands again only when dependencies or .NET tools change.

## 3. Run the app locally

You need two PowerShell terminals.

### Terminal 1 — start the API

```powershell
Set-Location "D:\Project\Civil Site Intelligence"

$env:Database__Path = "data/civil-site-local.db"
$env:Providers__NwsUserAgent = "CivilSiteIntelligence/0.2 (+mailto:ishtiaksajib.duengg@bec.edu.bd)"

dotnet run --project apps/api --launch-profile http
```

Leave this terminal running. The API is available at `http://localhost:5187`.

### Terminal 2 — check the API and start the web app

```powershell
Set-Location "D:\Project\Civil Site Intelligence"

Invoke-WebRequest http://localhost:5187/health
pnpm dev
```

Leave this terminal running and open this address in Microsoft Edge:

`http://localhost:5173/app`

Local development automatically uses the isolated `demo-user` account. Free-plan rules still apply, and Pro modules correctly appear as `not_entitled` without calling their providers.

Stop either process by selecting its terminal and pressing `Ctrl+C`.

## 4. Perform a basic report test

Create a report with this U.S. sample:

- Location: Houston, Texas
- Latitude: `29.7604`
- Longitude: `-95.3698`
- Radius: `1 mile`

Check that:

1. The report is created and at least one available module returns information.
2. Each module clearly shows its source status and limitations.
3. Pro modules show `not_entitled` for the development Free user.
4. The PDF downloads and has the Free-plan watermark.
5. A completed report can be saved for offline reading.
6. Starting a new report is disabled while the browser is offline.

A `partial` report is valid when one provider works and another provider is unavailable. Missing or unavailable information must never be treated as “no risk.”

Test the U.S.-only boundary with Toronto:

- Latitude: `43.6532`
- Longitude: `-79.3832`

The app must reject the location with HTTP 422 before creating a report or consuming quota.

## 5. Build and test the code

Stop the local API and web app, then run this complete verification from the project folder:

```powershell
Set-Location "D:\Project\Civil Site Intelligence"

pnpm lint
pnpm test
$env:VITE_ENABLE_DEMO_AUTH = "true"
$env:VITE_API_BASE_URL = "http://localhost:5187"
pnpm build

dotnet build CivilSiteIntelligence.slnx -c Release
dotnet test tests/CivilSite.Tests -c Release --filter "Category!=Live"

pnpm contracts:generate
git diff --exit-code -- apps/web/openapi.json apps/web/src/generated/api-schema.ts
```

The PWA build is created in `apps/web/dist`. The build must finish without errors, all tests must pass, and the contract check must show no differences.

## 6. Test the installable PWA before publishing

Start the API again by following Terminal 1 in section 3. In another PowerShell terminal, run:

```powershell
Set-Location "D:\Project\Civil Site Intelligence"

$env:VITE_API_BASE_URL = "http://localhost:5187"
$env:VITE_ENABLE_DEMO_AUTH = "true"
pnpm --filter @civil-site/web build
pnpm --filter @civil-site/web preview --host localhost --port 5173
```

Open `http://localhost:5173/app` in Microsoft Edge. Select **Apps > Install Civil Site Intelligence**.

Test the installed app:

1. Launch it from the Windows Start menu.
2. Create and open a report.
3. Download the PDF.
4. Save a completed report offline.
5. Disconnect the internet and reopen that saved report.
6. Confirm that a new report and Refresh are disabled offline.
7. Restore the internet connection and confirm that app updates ask for permission instead of silently reloading an active report.

This is a local PWA test. It is not the final Microsoft Store package.

## 7. Prepare the production app

Do not submit the local app address to Microsoft. First deploy the complete app to one stable HTTPS domain that you control.

Before packaging, production must have:

- Production Microsoft Entra External ID sign-in.
- Azure Maps for address search and maps.
- Stripe production billing and verified webhooks.
- Required government-provider keys stored in Azure Key Vault.
- PostgreSQL/PostGIS, report storage, migrations, backups, and current imported datasets.
- Production monitoring and alerts for report, provider, queue, PDF, and billing failures.
- Working account export and deletion.
- Public HTTPS pages for the privacy policy, terms, and support.
- Final legal and professional review.
- Passing accessibility, security, billing, offline, PDF, provider-failure, and representative-site tests.

The repository is still a beta foundation. Complete every unfinished release item in [IMPLEMENTATION_STATUS.md](docs/IMPLEMENTATION_STATUS.md) before Store submission.

Never place provider secrets, Stripe secrets, passwords, test accounts, or signing files in the PWA, Git repository, screenshots, or Store listing.

## 8. Use the approved Microsoft Store identity

Enter these values exactly when PWABuilder requests the Partner Center identity:

| Field | Value |
| --- | --- |
| App name | Civil Site Intelligence |
| Package identity name | `Sajib-Civil-Engineer-BD.CivilSiteIntelligence` |
| Publisher | `CN=5F94008D-1A8C-4CB5-AB4F-7470ED48FD13` |
| Publisher display name | `Sajib-Civil-Engineer-BD` |
| Store ID | `9PGHVHW7RJ1Z` |

Verify that the **Civil Site Intelligence** name reservation is still active in Partner Center before packaging.
Also verify the Partner Center account type against the current Store policy. Because
the public publisher name is `Sajib-Civil-Engineer-BD`, confirm with Microsoft
whether the submission must use a verified company account; convert or create the
correct account before submitting if required.

## 9. Package and submit to the Microsoft Store

Use this single publishing path:

1. Open the deployed production PWA in Edge and test sign-in, reports, billing, exports, offline reading, privacy links, and account deletion.
2. Enter the production HTTPS URL in [PWABuilder](https://www.pwabuilder.com/).
3. Fix every important manifest, service-worker, icon, HTTPS, and security finding in the PWABuilder report.
4. Select **Package for stores > Windows**.
5. Enter the exact identity values from section 8 and download the Windows package.
6. Test the package on clean supported Windows 10 and 11 computers. Test install, launch, upgrade, offline use, and uninstall.
7. Open the Civil Site Intelligence product in Partner Center and start a submission.
8. Set the Store download price to **Free**, the initial market to **United States**, and the category to **Productivity**. Use **Business** as the secondary category if it is available.
9. Upload the package created by PWABuilder.
10. Complete pricing and availability, properties, age rating, packages, Store listing, privacy information, and submission options.
11. Provide the final description, feature list, icons, subscription disclosure, privacy URL, terms URL, support contact, and at least four current screenshots.
12. Give Microsoft working Free and Pro certification accounts and clear test instructions through Partner Center. Never add these credentials to Git.
13. Explain the online-data requirement, Stripe subscription, Free allowance, partial results, location handling, offline limits, exports, and preliminary-screening disclaimer in the certification notes.
14. Publish the first approved release as hidden or available by direct link only.
15. Test production for seven days. Make the Store listing publicly discoverable only after there are no unresolved authentication, billing, privacy, provider, monitoring, or PDF problems.

Microsoft signs the certified Store MSIX package. You do not need to buy or manage a commercial code-signing certificate for this Store-only publishing path.

Current official guidance:

- [Turn a website into a high-quality Store PWA](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/pwa/turn-your-website-pwa)
- [Microsoft Store PWA submission checklist](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/pwa/create-app-submission)
- [Microsoft code-signing guidance](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options)
- [Current Microsoft Store policies](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)

## 10. Update the app after publishing

Normal hosted updates to the frontend, API, or service worker usually do not require a new Store package. Deploy them through the normal production release process.

Create a new PWABuilder package and Partner Center submission when you change the PWA manifest, app identity, name, icons, scope, start URL, declared capabilities, or package metadata.

## Essential troubleshooting

- **Port 5173 or 5187 is already being used:** stop the older app process, then start the API and web app again.
- **NWS is not configured:** restart the API after setting `Providers__NwsUserAgent` exactly as shown in section 3.
- **Address search or the map is unavailable:** Azure Maps is not required for the Houston coordinate test. Enter latitude and longitude directly.
- **The report is partial:** this is valid when at least one provider returned useful information. Review each module status and evidence.
- **The Free allowance is exhausted:** stop the API, change `Database__Path` to a new local filename, and restart it. Keep the old database if you need its reports.
