export type ModuleStatus = 'available' | 'no_data' | 'outside_coverage' | 'temporarily_unavailable' | 'not_entitled' | 'failed'
export type ReportStatus = 'queued' | 'running' | 'partial' | 'complete' | 'failed'
export type ModuleGroup = 'core' | 'context' | 'local'
export type PlanLevel = 'free' | 'pro'
export type ProviderReadinessState = 'ready' | 'plan_required' | 'configuration_required' | 'dataset_required' | 'approval_required' | 'network_degraded'
export type DataFreshness = 'live' | 'fresh_cache' | 'stale_cache' | 'imported'

export interface CensusGeography { stateName?: string; stateFips?: string; countyName?: string; countyFips?: string; placeName?: string; placeFips?: string; tract?: string; block?: string; sourceUrl: string; rawResponse: string }
export interface SiteSnapshot { latitude: number; longitude: number; radiusMiles: number; normalizedAddress?: string; capturedAt: string; geography?: CensusGeography }
export interface GeoJsonGeometry { type: string; coordinates: unknown }
export interface Observation { key: string; label: string; value: string; unit?: string; valueType: string; latitude?: number; longitude?: number; sourceEffectiveDate?: string; precisionNote?: string; geometry?: GeoJsonGeometry; distanceMiles?: number; observedAt?: string; validThrough?: string; sourceRecordId?: string }
export interface EvidenceArtifactReference { id: string; kind: string; contentType: string; sha256: string; bounds?: number[]; datasetVersion?: string; sourceUrl: string; retrievedAt: string }
export interface Evidence { providerId: string; providerName: string; sourceUrl: string; retrievedAt: string; responseSha256: string; effectiveDate?: string; coverageNote: string; disclaimer: string; datasetVersion?: string; schemaChecksum?: string; artifacts?: EvidenceArtifactReference[] }
export interface AttentionFlag { code: string; level: 'information' | 'review' | 'elevated'; title: string; explanation: string; observationKey: string }
export interface SubsourceResult { key: string; name: string; status: ModuleStatus; summary: string; sourceUrl: string }
export interface ModuleResult { moduleKey: string; status: ModuleStatus; summary: string; observations: Observation[]; evidence: Evidence[]; flags: AttentionFlag[]; warnings: string[]; retryable: boolean; upstreamLatencyMs: number; contextRadiusMiles?: number; subsources?: SubsourceResult[]; diagnosticCode?: string; sourceAttemptedAt?: string; dataFreshness?: DataFreshness }
export interface ReportDocument { id: string; userId: string; projectId: string; site: SiteSnapshot; status: ReportStatus; createdAt: string; updatedAt: string; modules: Record<string, ModuleResult>; quotaCredited: boolean; failureReason?: string; derivedFromReportId?: string; snapshotReason?: string }
export interface ProjectDocument { id: string; userId: string; name: string; createdAt: string; updatedAt: string }
export interface UsageSummary { plan: 'free' | 'pro'; reportsUsed: number; reportLimit: number; projectsUsed: number; projectLimit: number; periodStart: string; periodEnd: string; billingStatus?: string | null; graceEndsAt?: string | null; commerceMode?: 'disabled' | 'beta_grants' | 'stripe' | null; entitlementSource?: 'development' | 'beta_grant' | 'beta_developer' | 'stripe' | null; accessEndsAt?: string | null; reportsUnlimited: boolean; projectsUnlimited: boolean }
export interface ProviderInfo { module: string; title: string; group: ModuleGroup; sortOrder: number; provider: string; sourceUrl: string; requiredPlan: PlanLevel; coverage: string; freshness: string; contextRadiusMiles?: number; description: string; disclaimer: string }
export interface ProviderReadinessInfo { module: string; title: string; state: ProviderReadinessState; summary: string; action?: string }
export interface LocationSearchResult { label: string; latitude: number; longitude: number; confidence?: string }
export interface CreateReportInput { projectId?: string; latitude: number; longitude: number; radiusMiles: number; normalizedAddress?: string }
