import type { CreateReportInput, LocationSearchResult, ProjectDocument, ProviderInfo, ProviderReadinessInfo, ReportDocument, UsageSummary } from './types'
import type { SavedArtifact } from './offline'
import createClient from 'openapi-fetch'
import type { paths } from './generated/api-schema'
import { getApiHeaders } from './auth'

const apiBase = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(/\/$/, '') ?? ''
const contractClient = createClient<paths>({ baseUrl: apiBase })
contractClient.use({ onRequest: async ({ request }) => {
  const headers = await getApiHeaders()
  for (const [name, value] of Object.entries(headers)) request.headers.set(name, value)
  return request
} })
export class ApiError extends Error {
  readonly status: number
  readonly correlationId?: string
  constructor(message: string, status: number, correlationId?: string) { super(message); this.status = status; this.correlationId = correlationId }
}

interface ApiProblem { detail?: string; title?: string; correlationId?: string }

async function apiErrorFromResponse(response: Response, fallbackMessage: string) {
  const problem = await response.json().catch(() => undefined) as ApiProblem | undefined
  return new ApiError(problem?.detail ?? problem?.title ?? fallbackMessage, response.status, problem?.correlationId)
}

interface ContractResult { data?: unknown; error?: unknown; response: Response }
async function unwrap<T>(operation: Promise<unknown>): Promise<T> {
  const result = await operation as ContractResult
  if (!result.response.ok) {
    const problem = result.error as ApiProblem | undefined
    throw new ApiError(problem?.detail ?? problem?.title ?? 'The request could not be completed.', result.response.status, problem?.correlationId)
  }
  return result.data as T
}

export const api = {
  listProjects: () => unwrap<ProjectDocument[]>(contractClient.GET('/api/v1/projects')),
  createProject: (name: string) => unwrap<ProjectDocument>(contractClient.POST('/api/v1/projects', { body: { name } })),
  updateProject: (id: string, name: string) => unwrap<ProjectDocument>(contractClient.PUT('/api/v1/projects/{projectId}', { params: { path: { projectId: id } }, body: { name } })),
  deleteProject: (id: string) => unwrap<void>(contractClient.DELETE('/api/v1/projects/{projectId}', { params: { path: { projectId: id } } })),
  listReports: () => unwrap<ReportDocument[]>(contractClient.GET('/api/v1/reports')),
  getReport: (id: string) => unwrap<ReportDocument>(contractClient.GET('/api/v1/reports/{reportId}', { params: { path: { reportId: id } } })),
  createReport: (input: CreateReportInput) => unwrap<ReportDocument>(contractClient.POST('/api/v1/reports', { body: { ...input, projectId: input.projectId ?? null }, headers: { 'Idempotency-Key': crypto.randomUUID() } })),
  refreshReport: (id: string) => unwrap<ReportDocument>(contractClient.POST('/api/v1/reports/{reportId}/refresh', { params: { path: { reportId: id } }, headers: { 'Idempotency-Key': crypto.randomUUID() } })),
  retryModule: (id: string, moduleKey: string) => unwrap<ReportDocument>(contractClient.POST('/api/v1/reports/{reportId}/modules/{moduleKey}/retry', { params: { path: { reportId: id, moduleKey } }, headers: { 'Idempotency-Key': crypto.randomUUID() } })),
  getUsage: () => unwrap<UsageSummary>(contractClient.GET('/api/v1/usage')),
  deleteAccount: () => unwrap<void>(contractClient.DELETE('/api/v1/account')),
  getProviders: () => unwrap<ProviderInfo[]>(contractClient.GET('/api/v1/providers')),
  getProviderReadiness: () => unwrap<ProviderReadinessInfo[]>(contractClient.GET('/api/v1/providers/readiness')),
  searchLocations: (query: string) => unwrap<LocationSearchResult[]>(contractClient.GET('/api/v1/maps/search', { params: { query: { query } } })),
  reverseLocation: (latitude: number, longitude: number) => unwrap<LocationSearchResult>(contractClient.GET('/api/v1/maps/reverse', { params: { query: { latitude, longitude } } })),
  getMapToken: () => unwrap<{ token: string; expiresOn: string }>(contractClient.GET('/api/v1/maps/token')),
  getEvidenceArtifact: async (reportId: string, artifactId: string, expectedSha256?: string) => {
    const response = await fetch(`${apiBase}/api/v1/reports/${encodeURIComponent(reportId)}/artifacts/${encodeURIComponent(artifactId)}`, { headers: await getApiHeaders() })
    if (!response.ok) throw new ApiError('The evidence artifact could not be loaded.', response.status)
    const content = await response.blob()
    if (expectedSha256) {
      const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', await content.arrayBuffer()))
      const actual = Array.from(digest, value => value.toString(16).padStart(2, '0')).join('')
      if (actual !== expectedSha256.toLowerCase()) throw new ApiError('An evidence artifact failed its integrity check.', 500)
    }
    return content
  },
  getReportMap: async (reportId: string) => {
    const response = await fetch(`${apiBase}/api/v1/reports/${encodeURIComponent(reportId)}/map`, { headers: await getApiHeaders() })
    if (!response.ok) throw new ApiError('The report map could not be loaded.', response.status)
    const content = await response.blob()
    const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', await content.arrayBuffer()))
    const sha256 = Array.from(digest, value => value.toString(16).padStart(2, '0')).join('')
    const expected = response.headers.get('X-Artifact-Sha256')?.toLowerCase()
    if (expected && expected !== sha256) throw new ApiError('The report map failed its integrity check.', 500)
    return { content, contentType: content.type || 'image/png', sha256 }
  },
  getOfflineArtifacts: async (report: ReportDocument): Promise<SavedArtifact[]> => {
    const references = Object.values(report.modules).flatMap(module => module.evidence.flatMap(evidence => evidence.artifacts ?? []))
    const evidence = await Promise.all(references.map(async reference => {
      const content = await api.getEvidenceArtifact(report.id, reference.id, reference.sha256)
      const sha256 = reference.sha256.toLowerCase()
      return { key: `${report.id}:${reference.id}`, reportId: report.id, artifactId: reference.id,
        contentType: reference.contentType, sha256, content }
    }))
    try {
      const map = await api.getReportMap(report.id)
      evidence.push({ key: `${report.id}:overview-map`, reportId: report.id, artifactId: 'overview-map',
        contentType: map.contentType, sha256: map.sha256, content: map.content })
    } catch { /* Local development can use the built-in coordinate map without Azure Maps. */ }
    return evidence
  },
  createCheckout: () => unwrap<{ url: string }>(contractClient.POST('/api/v1/billing/checkout')),
  createPortal: () => unwrap<{ url: string }>(contractClient.POST('/api/v1/billing/portal')),
  markOffline: async (reportId: string, deviceId: string) => {
    const response = await fetch(`${apiBase}/api/v1/offline-copies/${reportId}`, { method: 'PUT', headers: { ...(await getApiHeaders()), 'Content-Type': 'application/json' }, body: JSON.stringify({ deviceId }) })
    if (!response.ok) throw new ApiError('Offline-copy metadata could not be saved.', response.status)
  },
  unmarkOffline: async (reportId: string, deviceId: string) => {
    const response = await fetch(`${apiBase}/api/v1/offline-copies/${reportId}?deviceId=${encodeURIComponent(deviceId)}`, { method: 'DELETE', headers: await getApiHeaders() })
    if (!response.ok) throw new ApiError('Offline-copy metadata could not be removed.', response.status)
  },
  getBranding: async () => {
    const response = await fetch(`${apiBase}/api/v1/account/branding`, { headers: await getApiHeaders() })
    if (!response.ok) throw new ApiError('Branding status could not be loaded.', response.status)
    return response.json() as Promise<{ hasLogo: boolean }>
  },
  uploadLogo: async (file: File) => {
    const body = new FormData()
    body.append('logo', file)
    const response = await fetch(`${apiBase}/api/v1/account/branding/logo`, { method: 'PUT', headers: await getApiHeaders(), body })
    if (!response.ok) throw new ApiError((await response.json().catch(() => null) as { detail?: string; error?: string } | null)?.detail ?? 'The logo could not be uploaded.', response.status)
    return response.json() as Promise<{ hasLogo: boolean }>
  },
  deleteLogo: async () => {
    const response = await fetch(`${apiBase}/api/v1/account/branding/logo`, { method: 'DELETE', headers: await getApiHeaders() })
    if (!response.ok) throw new ApiError('The logo could not be removed.', response.status)
  },
  getLogoDataUrl: async () => {
    const response = await fetch(`${apiBase}/api/v1/account/branding/logo`, { headers: await getApiHeaders() })
    if (!response.ok) throw new ApiError('The logo could not be loaded.', response.status)
    const logo = await response.blob()
    return await new Promise<string>((resolve, reject) => { const reader = new FileReader(); reader.onload = () => resolve(String(reader.result)); reader.onerror = () => reject(reader.error); reader.readAsDataURL(logo) })
  },
  download: async (path: string, fallbackName: string) => {
    const response = await fetch(`${apiBase}${path}`, { headers: await getApiHeaders() })
    if (!response.ok) throw await apiErrorFromResponse(response, 'The export could not be downloaded.')
    const blob = await response.blob()
    const anchor = document.createElement('a')
    anchor.href = URL.createObjectURL(blob)
    anchor.download = fallbackName
    anchor.click()
    URL.revokeObjectURL(anchor.href)
  },
  exportAccount: () => api.download('/api/v1/account/export', `civil-site-account-${new Date().toISOString().slice(0, 10)}.json`),
}
