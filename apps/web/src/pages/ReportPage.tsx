import { useEffect, useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useParams } from 'react-router-dom'
import { Button, Spinner } from '@fluentui/react-components'
import { ArrowDownload24Regular, ArrowSync24Regular, LockClosed24Regular, Save24Regular } from '@fluentui/react-icons'
import { api, ApiError } from '../api'
import { MapPanel } from '../components/MapPanel'
import { OperationNotice } from '../components/OperationNotice'
import { StatusBadge } from '../components/StatusBadge'
import { getOfflineDeviceId, offlineReports } from '../offline'
import { useOnlineStatus } from '../hooks/useOnlineStatus'
import type { EvidenceArtifactReference, ModuleResult, ProviderInfo, ReportDocument } from '../types'
import { safeExternalUrl } from '../urlSafety'

const groupTitles = { core: 'Core', context: 'Context', local: 'Local' } as const

export function ReportPage() {
  const { id = '' } = useParams()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [active, setActive] = useState('overview')
  const [saved, setSaved] = useState(false)
  const [offlineMessage, setOfflineMessage] = useState<string>()
  const [loadedOffline, setLoadedOffline] = useState(false)
  const isOnline = useOnlineStatus()
  const usageQuery = useQuery({ queryKey: ['usage'], queryFn: api.getUsage })
  const providerQuery = useQuery({ queryKey: ['providers'], queryFn: api.getProviders, staleTime: 24 * 60 * 60 * 1000 })
  const reportQuery = useQuery({
    queryKey: ['report', id],
    queryFn: async () => {
      try { if (!isOnline) throw new Error('Offline'); const live = await api.getReport(id); setLoadedOffline(false); return live }
      catch (error) { const offline = await offlineReports.get(id); if (offline) { setLoadedOffline(true); return offline } throw error }
    },
    refetchInterval: query => ['queued', 'running'].includes(query.state.data?.status ?? '') ? 1500 : false,
  })
  const refresh = useMutation({ mutationFn: () => api.refreshReport(id), onSuccess: result => { void queryClient.invalidateQueries({ queryKey: ['reports'] }); navigate(`/app/report/${result.id}`) } })
  const retryModule = useMutation({ mutationFn: (moduleKey: string) => api.retryModule(id, moduleKey), onSuccess: result => { void queryClient.invalidateQueries({ queryKey: ['reports'] }); navigate(`/app/report/${result.id}`) } })
  const pdfDownload = useMutation({ mutationFn: (reportId: string) => api.download(`/api/v1/reports/${reportId}/pdf`, `civil-site-${reportId.slice(0, 8)}.pdf`) })
  const report = reportQuery.data
  useEffect(() => { if (report) void offlineReports.get(report.id).then(value => setSaved(Boolean(value))) }, [report])

  const definitions = useMemo(() => {
    if (!report) return []
    const running = report.status === 'queued' || report.status === 'running'
    if (providerQuery.data?.length) return providerQuery.data.filter(item => running || Boolean(report.modules[item.module])).toSorted((a, b) => a.sortOrder - b.sortOrder)
    return Object.keys(report.modules).map((module, index) => ({
      module, title: titleCase(module), group: 'core', sortOrder: index, provider: module, sourceUrl: '', requiredPlan: 'free', coverage: '', freshness: '', description: '', disclaimer: '',
    } satisfies ProviderInfo))
  }, [providerQuery.data, report])
  const definitionMap = useMemo(() => new Map(definitions.map(item => [item.module, item])), [definitions])
  const orderedModules = useMemo(() => report ? Object.values(report.modules).sort((a, b) => (definitionMap.get(a.moduleKey)?.sortOrder ?? 999) - (definitionMap.get(b.moduleKey)?.sortOrder ?? 999)) : [], [definitionMap, report])

  if (reportQuery.isLoading) return <div className="center-state"><Spinner size="large" /><strong>Loading report workspace</strong></div>
  if (!report) {
    const error = reportQuery.error
    const status = error instanceof ApiError ? error.status : undefined
    const title = !isOnline ? 'Report is not available offline' : status === 404 ? 'Report not found' : status === 401 || status === 403 ? 'Report access denied' : 'Report temporarily unavailable'
    const message = !isOnline ? 'Connect to the internet or save this report for offline use before disconnecting.' : status === 404 ? 'The report may have been deleted or the link may be incorrect.' : status === 401 || status === 403 ? 'Sign in with the account that owns this report.' : 'The report service could not be reached. Try again shortly.'
    return <div className="center-state"><h2>{title}</h2><OperationNotice error={error} message={message} /></div>
  }
  const canSaveOffline = report.status === 'complete' || report.status === 'partial'
  const saveOffline = async () => {
    const deviceId = getOfflineDeviceId()
    if (saved) {
      await offlineReports.remove(report.id); setSaved(false)
      setOfflineMessage(undefined)
      if (isOnline) void api.unmarkOffline(report.id, deviceId).catch(() => undefined)
    } else if (canSaveOffline) {
      if (!isOnline) { setOfflineMessage('Connect to the internet once to save this report and its evidence files.'); return }
      try {
        const artifacts = await api.getOfflineArtifacts(report)
        await offlineReports.save(report, artifacts); setSaved(true); setOfflineMessage(undefined)
        void api.markOffline(report.id, deviceId).catch(() => undefined)
      } catch { setOfflineMessage('The offline copy was not saved because one or more required evidence files could not be downloaded.') }
    }
  }
  const activeDefinition = definitionMap.get(active)
  const hasPro = usageQuery.data?.plan === 'pro'
  const operationError = refresh.error ?? retryModule.error ?? pdfDownload.error ?? providerQuery.error ?? usageQuery.error
  return <div className="report-page">
    <header className="report-header"><div><span className="section-kicker">SITE REPORT · {report.id.slice(0, 8).toUpperCase()}</span><h1>{report.site.normalizedAddress || 'Selected site'}</h1><p>{report.site.latitude.toFixed(6)}, {report.site.longitude.toFixed(6)} · {report.site.radiusMiles} mile radius · Snapshot {new Date(report.createdAt).toLocaleString()}{report.derivedFromReportId ? ` · Source retry derived from ${report.derivedFromReportId.slice(0, 8).toUpperCase()}` : ''}</p></div><div className="report-actions"><StatusBadge status={report.status}/><Button icon={<ArrowSync24Regular />} onClick={() => refresh.mutate()} disabled={!isOnline || refresh.isPending}>Refresh</Button><Button icon={<Save24Regular />} onClick={() => void saveOffline()} disabled={!saved && !canSaveOffline}>{saved ? 'Remove offline' : 'Save offline'}</Button><Button appearance="primary" icon={<ArrowDownload24Regular />} disabled={!isOnline || pdfDownload.isPending} onClick={() => pdfDownload.mutate(report.id)}>PDF</Button></div></header>
    <OperationNotice error={operationError} />
    {(!isOnline || loadedOffline) && <p className="module-warning">You are viewing a historical saved snapshot. Live observations are not being refreshed.</p>}
    {offlineMessage && <p className="module-warning" role="status">{offlineMessage}</p>}
    <nav className="report-tabs grouped report-tabs-desktop" aria-label="Report sections"><button aria-current={active === 'overview' ? 'page' : undefined} className={active === 'overview' ? 'active' : ''} onClick={() => setActive('overview')}>Overview</button>{(['core', 'context', 'local'] as const).map(group => {
      const items = definitions.filter(item => item.group === group)
      return items.length > 0 && <span className="tab-group" key={group}><span className="tab-group-label">{groupTitles[group]}</span>{items.map(item => <button key={item.module} aria-current={active === item.module ? 'page' : undefined} className={active === item.module ? 'active' : ''} onClick={() => setActive(item.module)}>{item.title}{item.requiredPlan === 'pro' && !report.modules[item.module] ? <LockClosed24Regular aria-label="Pro"/> : null}</button>)}</span>
    })}<button aria-current={active === 'evidence' ? 'page' : undefined} className={active === 'evidence' ? 'active' : ''} onClick={() => setActive('evidence')}>Evidence</button></nav>
    <label className="report-section-select"><span>Report section</span><select value={active} onChange={event => setActive(event.target.value)}><option value="overview">Overview</option>{(['core', 'context', 'local'] as const).map(group => <optgroup key={group} label={groupTitles[group]}>{definitions.filter(item => item.group === group).map(item => <option value={item.module} key={item.module}>{item.title}{item.requiredPlan === 'pro' && !report.modules[item.module] ? ' — Pro' : ''}</option>)}</optgroup>)}<option value="evidence">Evidence</option></select></label>
    {['queued', 'running'].includes(report.status) && <div className="processing-banner"><Spinner size="tiny"/><div><strong>Screening authoritative U.S. sources</strong><span>{Object.keys(report.modules).length} of {definitions.length || 'available'} modules have responded. Available sections appear as they finish.</span></div></div>}
    {active === 'overview' ? <Overview report={report} modules={orderedModules} definitions={definitions} onOpen={setActive} historicalSnapshot={!isOnline || loadedOffline} hasPro={hasPro} /> : active === 'evidence' ? <EvidenceView reportId={report.id} modules={orderedModules} /> : <ModuleView reportId={report.id} module={report.modules[active]} title={activeDefinition?.title ?? titleCase(active)} hasPro={hasPro} retrying={retryModule.isPending} onRetry={() => retryModule.mutate(active)} onUpgrade={() => navigate('/app/account')} />}
  </div>
}

function Overview({ report, modules, definitions, onOpen, historicalSnapshot, hasPro }: { report: ReportDocument; modules: ModuleResult[]; definitions: ProviderInfo[]; onOpen: (value: string) => void; historicalSnapshot: boolean; hasPro: boolean }) {
  const flags = modules.flatMap(module => module.flags.map(flag => ({ ...flag, module: module.moduleKey })))
  const [staticMapUrl, setStaticMapUrl] = useState<string>()
  useEffect(() => {
    if (!historicalSnapshot) { setStaticMapUrl(undefined); return }
    let currentUrl: string | undefined
    void offlineReports.getArtifact(report.id, 'overview-map').then(content => {
      if (!content) return
      currentUrl = URL.createObjectURL(content)
      setStaticMapUrl(currentUrl)
    })
    return () => { if (currentUrl) URL.revokeObjectURL(currentUrl) }
  }, [historicalSnapshot, report.id])
  return <div className="report-grid">
    <div className="report-map-column"><MapPanel latitude={report.site.latitude} longitude={report.site.longitude} radiusMiles={report.site.radiusMiles} modules={report.modules} historicalSnapshot={historicalSnapshot} staticMapUrl={staticMapUrl}/><div className="map-legend"><strong>SCREENING AREA</strong><span><i className="dot site"/>Selected site point</span><span><i className="ring"/>Approximate screening radius</span><small>Layers are contextual; source observations remain authoritative.</small></div></div>
    <div className="insight-column">
      <div className="summary-card"><span className="section-kicker">SOURCE STATUS</span><h2>Site intelligence</h2><div className="module-grid">{definitions.map(definition => {
        const module = report.modules[definition.module]
        return <button key={definition.module} onClick={() => onOpen(definition.module)}><span>{definition.title}</span>{module ? <><StatusBadge status={module.status} label={module.status === 'not_entitled' && hasPro ? 'Not included in this snapshot' : undefined}/><small>{module.status === 'not_entitled' && hasPro ? 'This source was not included when this historical snapshot was generated.' : module.summary}</small></> : <><span className="pending-dot">Pending</span><small>Waiting for the source adapter</small></>}</button>
      })}</div></div>
      <div className="attention-card"><div className="section-heading compact"><div><span className="section-kicker">DETERMINISTIC ATTENTION RULES</span><h2>Attention items</h2></div><strong>{flags.length}</strong></div>{flags.length === 0 ? <p className="quiet-copy">No attention rules have fired yet. This is not a statement of no risk.</p> : <div className="flag-list">{flags.map(flag => <button key={`${flag.module}-${flag.code}`} onClick={() => onOpen(flag.module)}><span className={`flag-level ${flag.level}`}/><div><strong>{flag.title}</strong><p>{flag.explanation}</p></div></button>)}</div>}</div>
    </div>
  </div>
}

function ModuleView({ reportId, module, title, hasPro, retrying, onRetry, onUpgrade }: { reportId: string; module?: ModuleResult; title: string; hasPro: boolean; retrying: boolean; onRetry: () => void; onUpgrade: () => void }) {
  const isOnline = useOnlineStatus()
  if (!module) return <div className="center-state"><Spinner/><h2>{title} is still pending</h2><p>The section will appear when its provider responds.</p></div>
  const historicalEntitlement = module.status === 'not_entitled' && hasPro
  return <div className="module-view"><header><div><span className="section-kicker">SOURCE MODULE{module.contextRadiusMiles ? ` · ${module.contextRadiusMiles} MI CONTEXT` : ''}</span><h2>{title}</h2><p>{historicalEntitlement ? 'This source was not included when this snapshot was generated before your current Pro access.' : module.summary}</p></div><div className="module-actions"><StatusBadge status={module.status} label={historicalEntitlement ? 'Not included in this snapshot' : undefined}/>{module.status === 'not_entitled' && (hasPro ? <Button icon={retrying ? <Spinner size="tiny"/> : <ArrowSync24Regular/>} disabled={retrying || !isOnline} onClick={onRetry}>Run source in new snapshot</Button> : <Button icon={<LockClosed24Regular/>} onClick={onUpgrade}>View Pro</Button>)}{module.status !== 'not_entitled' && module.retryable && <Button icon={retrying ? <Spinner size="tiny"/> : <ArrowSync24Regular/>} disabled={retrying || !isOnline} onClick={onRetry}>Retry into new snapshot</Button>}</div></header>
    {historicalEntitlement && <OperationNotice kind="status" message="Running this source creates a new derived report snapshot. This original report and its evidence remain unchanged." />}
    {(module.sourceAttemptedAt || module.dataFreshness || module.diagnosticCode) && <div className="module-runtime-meta">{module.sourceAttemptedAt && <span>Attempted {new Date(module.sourceAttemptedAt).toLocaleString()}</span>}{module.dataFreshness && <span>Data: {titleCase(module.dataFreshness)}</span>}{module.diagnosticCode && <span>Diagnostic: <code>{module.diagnosticCode}</code></span>}</div>}
    {module.subsources && module.subsources.length > 0 && <div className="subsource-list">{module.subsources.map(source => <article key={source.key}><div><strong>{source.name}</strong><StatusBadge status={source.status}/></div><p>{source.summary}</p></article>)}</div>}
    {module.observations.length > 0 && <div className="observation-grid">{module.observations.map(item => { const sourceUrl = safeExternalUrl(item.sourceRecordId); return <article key={item.key}><span>{item.label}</span>{item.valueType === 'link' && sourceUrl ? <a href={sourceUrl} target="_blank" rel="noreferrer"><strong>{item.value}</strong></a> : <strong>{item.value} {item.unit}</strong>}<div className="observation-meta">{item.distanceMiles != null && <small>{item.distanceMiles.toFixed(2)} mi away</small>}{item.observedAt && <small>Observed {new Date(item.observedAt).toLocaleString()}</small>}{item.validThrough && <small>Valid through {new Date(item.validThrough).toLocaleString()}</small>}{item.sourceEffectiveDate && <small>Source date {item.sourceEffectiveDate}</small>}</div>{item.precisionNote && <small>{item.precisionNote}</small>}</article> })}</div>}
    {module.flags.map(flag => <div className="attention-notice" key={flag.code}><span className={`flag-level ${flag.level}`}/><div><strong>{flag.title}</strong><p>{flag.explanation}</p></div></div>)}
    {module.warnings.map(warning => <p className="module-warning" key={warning}>{warning}</p>)}
    <EvidenceView reportId={reportId} modules={[module]} />
  </div>
}

function EvidenceView({ reportId, modules }: { reportId: string; modules: ModuleResult[] }) {
  const evidence = modules.flatMap(module => module.evidence.map(item => ({ ...item, module: module.moduleKey })))
  return <section className="evidence-view"><div className="section-heading"><div><span className="section-kicker">AUDIT TRAIL</span><h2>Evidence and limitations</h2></div></div>{evidence.length === 0 ? <p className="quiet-copy">No provider evidence has been captured yet.</p> : <div className="evidence-list">{evidence.map(item => { const sourceUrl = safeExternalUrl(item.sourceUrl); return <article key={`${item.providerId}-${item.responseSha256}`}><div><strong>{item.providerName}</strong><StatusBadge status="available"/></div><dl><dt>Module</dt><dd>{item.module}</dd><dt>Retrieved</dt><dd>{new Date(item.retrievedAt).toLocaleString()}</dd>{item.effectiveDate && <><dt>Effective</dt><dd>{item.effectiveDate}</dd></>}{item.datasetVersion && <><dt>Dataset version</dt><dd>{item.datasetVersion}</dd></>}{item.schemaChecksum && <><dt>Schema checksum</dt><dd><code>{item.schemaChecksum}</code></dd></>}<dt>Coverage</dt><dd>{item.coverageNote}</dd><dt>Response SHA-256</dt><dd><code>{item.responseSha256}</code></dd></dl>{item.artifacts?.map(artifact => <EvidenceArtifactPreview key={artifact.id} reportId={reportId} artifact={artifact}/>) }<p>{item.disclaimer}</p>{sourceUrl && <a href={sourceUrl} target="_blank" rel="noreferrer">Open authoritative request/source</a>}</article> })}</div>}</section>
}

function EvidenceArtifactPreview({ reportId, artifact }: { reportId: string; artifact: EvidenceArtifactReference }) {
  const [source, setSource] = useState<string>()
  const isOnline = useOnlineStatus()
  const artifactQuery = useQuery({
    queryKey: ['evidence-artifact', reportId, artifact.id],
    queryFn: async () => {
      if (isOnline) {
        try { return await api.getEvidenceArtifact(reportId, artifact.id, artifact.sha256) } catch { /* use offline copy */ }
      }
      const offline = await offlineReports.getArtifact(reportId, artifact.id)
      if (!offline) throw new Error('Evidence artifact is not available offline.')
      return offline
    },
    staleTime: Infinity,
  })
  useEffect(() => {
    if (!artifactQuery.data) return
    const url = URL.createObjectURL(artifactQuery.data)
    setSource(url)
    return () => URL.revokeObjectURL(url)
  }, [artifactQuery.data])
  return <figure className="evidence-artifact">{artifactQuery.isLoading && <Spinner size="tiny"/>}<OperationNotice error={artifactQuery.error} />{source && artifact.contentType.startsWith('image/') && <img src={source} alt={`${artifact.kind} evidence`}/>}<figcaption>{titleCase(artifact.kind)} · {artifact.datasetVersion ?? 'version recorded by source'} · SHA-256 <code>{artifact.sha256}</code></figcaption></figure>
}

function titleCase(value: string) {
  return value.replaceAll('_', ' ').replace(/\b\w/g, character => character.toUpperCase())
}
