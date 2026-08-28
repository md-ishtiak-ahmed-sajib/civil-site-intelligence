import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'

const report = {
  id: 'report-release-test', userId: 'demo-user', projectId: 'project-1', status: 'complete', quotaCredited: true,
  createdAt: '2026-08-17T12:00:00Z', updatedAt: '2026-08-17T12:00:00Z',
  site: { latitude: 29.7604, longitude: -95.3698, radiusMiles: 1, normalizedAddress: 'Houston, Texas', capturedAt: '2026-08-17T12:00:00Z' },
  modules: {
    climate: {
      moduleKey: 'climate', status: 'not_entitled', summary: 'Climate is available on the Pro plan.', retryable: false,
      upstreamLatencyMs: 0, contextRadiusMiles: 50, flags: [], warnings: [], observations: [], evidence: [],
    },
    land_cover: {
      moduleKey: 'land_cover', status: 'available', summary: 'Annual NLCD 2025 land cover is available.', retryable: true,
      upstreamLatencyMs: 100, contextRadiusMiles: 1, flags: [], warnings: [], observations: [],
      evidence: [{ providerId: 'usgs-nlcd', providerName: 'USGS / MRLC Annual NLCD', sourceUrl: 'https://www.mrlc.gov/', retrievedAt: '2026-08-17T12:00:00Z', responseSha256: 'a'.repeat(64), effectiveDate: '2025', datasetVersion: 'Annual NLCD CU C1.2', coverageNote: 'CONUS', disclaimer: 'Preliminary screening only.', artifacts: [{ id: 'nlcd-land-cover-map', kind: 'land-cover-map', contentType: 'image/png', sha256: '4c4b6a3be1314ab86138bef4314dde022e600960d8689a2c8f8631802d20dab6', bounds: [-95.4, 29.7, -95.3, 29.8], datasetVersion: 'Annual NLCD CU C1.2', sourceUrl: 'https://example.test/map', retrievedAt: '2026-08-17T12:00:00Z' }] }]
    }
  }
}

let reportStatus: 'complete' | 'partial' = 'complete'
let pdfEnabled = false
const derivedReportId = 'derived-report-release-test'

test.beforeEach(async ({ page }) => {
  reportStatus = 'complete'
  pdfEnabled = false
  await page.route('**/api/v1/**', async route => {
    const url = new URL(route.request().url())
    if (url.pathname === '/api/v1/providers') return route.fulfill({ json: [
      { module: 'climate', title: 'Climate', group: 'context', sortOrder: 9, provider: 'NOAA', sourceUrl: 'https://www.ncei.noaa.gov/', requiredPlan: 'pro', coverage: 'U.S.', freshness: 'Normals', contextRadiusMiles: 50, description: 'Climate context', disclaimer: 'Preliminary screening only.' },
      { module: 'land_cover', title: 'Land Cover', group: 'context', sortOrder: 14, provider: 'USGS', sourceUrl: 'https://www.mrlc.gov/', requiredPlan: 'pro', coverage: 'U.S.', freshness: 'Annual', contextRadiusMiles: null, description: 'Land cover', disclaimer: 'Preliminary screening only.' },
    ] })
    if (url.pathname === '/api/v1/usage') return route.fulfill({ json: { plan: 'pro', reportsUsed: 1, reportLimit: 25, projectsUsed: 1, projectLimit: 100, commerceMode: 'beta_grants', entitlementSource: 'beta_developer', reportsUnlimited: true, projectsUnlimited: true } })
    if (url.pathname === `/api/v1/reports/${report.id}`) return route.fulfill({ json: { ...report, status: reportStatus } })
    if (url.pathname === `/api/v1/reports/${derivedReportId}`) return route.fulfill({ json: { ...report, id: derivedReportId, derivedFromReportId: report.id, snapshotReason: 'module_retry:climate', modules: { ...report.modules, climate: { ...report.modules.climate, status: 'available', summary: 'Climate source completed in this derived snapshot.' } } } })
    if (url.pathname === `/api/v1/reports/${report.id}/modules/climate/retry` && route.request().method() === 'POST') return route.fulfill({ json: { ...report, id: derivedReportId, derivedFromReportId: report.id, snapshotReason: 'module_retry:climate' } })
    if (url.pathname === `/api/v1/reports/${report.id}/map`) return route.fulfill({
      contentType: 'image/png',
      headers: { 'X-Artifact-Sha256': '4c4b6a3be1314ab86138bef4314dde022e600960d8689a2c8f8631802d20dab6', 'X-Snapshot-Id': report.id },
      body: Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]),
    })
    if (url.pathname === `/api/v1/reports/${report.id}/pdf` && pdfEnabled) return route.fulfill({ contentType: 'application/pdf', body: '%PDF-1.4\n%%EOF' })
    if (url.pathname.endsWith('/artifacts/nlcd-land-cover-map')) return route.fulfill({ contentType: 'image/png', body: Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]) })
    if (url.pathname.startsWith('/api/v1/offline-copies/')) return route.fulfill({ status: route.request().method() === 'DELETE' ? 204 : 200, json: {} })
    if (url.pathname === '/api/v1/maps/token') return route.fulfill({ status: 503, json: { title: 'Maps unavailable in test' } })
    return route.fulfill({ status: 404, json: { title: 'Not found' } })
  })
})

test('public legal and support pages do not require sign-in', async ({ page }) => {
  const pages = [
    ['/privacy', 'Civil Site Intelligence Privacy Policy'],
    ['/terms', 'Civil Site Intelligence terms of use'],
    ['/support', 'Civil Site Intelligence support'],
    ['/account-data', 'Civil Site Intelligence account data controls'],
  ] as const
  for (const [path, heading] of pages) {
    await page.goto(path)
    await expect(page.getByRole('heading', { level: 1, name: new RegExp(heading, 'i') })).toBeVisible()
    await expect(page.getByRole('navigation', { name: 'Legal and support navigation' })).toBeVisible()
    const accessibility = await new AxeBuilder({ page }).analyze()
    expect(accessibility.violations.filter(violation => violation.impact === 'critical')).toEqual([])
  }
})

test('report evidence is accessible and survives an offline reload', async ({ page, context }) => {
  await page.goto(`/app/report/${report.id}`)
  await expect(page.getByRole('heading', { name: 'Houston, Texas' })).toBeVisible()
  await page.getByRole('button', { name: 'Land Cover', exact: true }).click()
  await expect(page.getByText('Annual NLCD CU C1.2', { exact: true })).toBeVisible()
  await expect(page.getByAltText('land-cover-map evidence')).toBeVisible()
  const accessibility = await new AxeBuilder({ page }).analyze()
  expect(accessibility.violations.filter(violation => violation.impact === 'critical')).toEqual([])

  await page.getByRole('button', { name: 'Save offline' }).click()
  await expect(page.getByRole('button', { name: 'Remove offline' })).toBeVisible()
  await context.setOffline(true)
  await page.unroute('**/api/v1/**')
  await page.reload()
  await expect(page.getByText(/historical saved snapshot/i)).toBeVisible()
  await expect(page.getByAltText(/historical site map centered/i)).toBeVisible()
  await page.getByRole('button', { name: 'Land Cover', exact: true }).click()
  await expect(page.getByAltText('land-cover-map evidence')).toBeVisible()
  await context.setOffline(false)
})

test('development sign-in reaches report creation and shows a U.S.-only rejection', async ({ page }) => {
  let createRequests = 0
  await page.route('**/api/v1/reports', async route => {
    if (route.request().method() !== 'POST') return route.fallback()
    createRequests += 1
    return route.fulfill({
      status: 422,
      contentType: 'application/problem+json',
      body: JSON.stringify({ title: 'Location outside supported coverage', detail: 'Civil Site Intelligence accepts only U.S. locations and eligible territories.' }),
    })
  })
  await page.goto('/app/new')
  await expect(page.getByText('Demo Consultant')).toBeVisible()
  await page.getByLabel('Latitude').fill('43.6532')
  await page.getByLabel('Longitude').fill('-79.3832')
  await page.getByRole('button', { name: /generate site report/i }).click()
  await expect(page.getByRole('alert').filter({ hasText: 'Civil Site Intelligence accepts only U.S. locations' })).toBeVisible()
  expect(createRequests).toBe(1)
})

test('a partial report remains readable and its PDF can be downloaded', async ({ page }) => {
  reportStatus = 'partial'
  pdfEnabled = true
  await page.goto(`/app/report/${report.id}`)
  await expect(page.getByText('Partial report', { exact: true })).toBeVisible()
  const downloadPromise = page.waitForEvent('download')
  await page.getByRole('button', { name: 'PDF' }).click()
  const download = await downloadPromise
  expect(download.suggestedFilename()).toBe('civil-site-report-r.pdf')
})

test('historical entitlement is explained and source retry navigates to a derived snapshot', async ({ page }) => {
  await page.goto(`/app/report/${report.id}`)
  await page.getByRole('button', { name: 'Climate', exact: true }).click()
  await expect(page.getByText('Not included in this snapshot', { exact: true })).toBeVisible()
  await expect(page.getByText(/before your current Pro access/i)).toBeVisible()
  await page.getByRole('button', { name: 'Run source in new snapshot' }).click()
  await expect(page).toHaveURL(new RegExp(`/app/report/${derivedReportId}$`))
  await expect(page.getByText(/derived from REPORT-R/i)).toBeVisible()
})

test('responsive navigation keeps accessible names and exposes grouped report sections', async ({ page }) => {
  await page.setViewportSize({ width: 1100, height: 900 })
  await page.goto(`/app/report/${report.id}`)
  await expect(page.getByRole('link', { name: 'Projects' })).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Report section' })).toBeVisible()
  await page.getByRole('combobox', { name: 'Report section' }).selectOption('land_cover')
  await expect(page.getByRole('heading', { name: 'Land Cover' })).toBeVisible()
  const compactAccessibility = await new AxeBuilder({ page }).analyze()
  expect(compactAccessibility.violations.filter(violation => violation.impact === 'critical')).toEqual([])

  await page.setViewportSize({ width: 760, height: 900 })
  await expect(page.getByRole('link', { name: 'Projects' })).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Report section' })).toBeVisible()
})

test('map authorization failure shows an accessible fallback and retry action', async ({ page }) => {
  await page.goto(`/app/report/${report.id}`)
  await expect(page.getByRole('alert')).toContainText('Map temporarily unavailable')
  await expect(page.getByRole('img', { name: /map preview centered at 29\.76040, -95\.36980/i })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Retry map' })).toBeVisible()

  await page.getByRole('button', { name: 'Retry map' }).click()
  await expect(page.getByRole('alert')).toContainText('Map temporarily unavailable')
})

test('report remains accessible with forced colors and reduced motion', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark', forcedColors: 'active', reducedMotion: 'reduce' })
  await page.setViewportSize({ width: 960, height: 720 })
  await page.goto(`/app/report/${report.id}`)

  await expect(page.getByRole('link', { name: 'Projects' })).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Report section' })).toBeVisible()
  await expect(page.getByRole('alert')).toContainText('Map temporarily unavailable')
  const accessibility = await new AxeBuilder({ page }).analyze()
  expect(accessibility.violations.filter(violation => violation.impact === 'critical')).toEqual([])
})

test('developer beta account labels do not imply payment or join words', async ({ page }) => {
  await page.goto('/app/account')
  await expect(page.getByRole('heading', { name: 'Developer Beta Pro' })).toBeVisible()
  await expect(page.getByText('No payment is collected. This access is available only in the private beta and can be revoked.')).toBeVisible()
  await expect(page.getByText('Private beta access', { exact: true })).toBeVisible()
  await expect(page.getByText('reports used · Unlimited allowance', { exact: true })).toBeVisible()
  await expect(page.getByText('Unlimited report runs in this private beta', { exact: true })).toBeVisible()
})
