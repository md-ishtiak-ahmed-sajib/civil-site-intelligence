import { useQuery } from '@tanstack/react-query'
import { Database24Regular, Open24Regular, ShieldCheckmark24Regular } from '@fluentui/react-icons'
import { api } from '../api'
import { safeExternalUrl } from '../urlSafety'
import { OperationNotice } from '../components/OperationNotice'

export function SourcesPage() {
  const providers = useQuery({ queryKey: ['providers'], queryFn: api.getProviders })
  const readiness = useQuery({ queryKey: ['provider-readiness'], queryFn: api.getProviderReadiness, refetchInterval: 60_000 })
  const stateLabel = (state: string) => ({ ready: 'Ready', plan_required: 'Plan required', configuration_required: 'Configuration required', dataset_required: 'Dataset required', approval_required: 'Approval required', network_degraded: 'Network degraded' }[state] ?? state)
  return <div className="page-stack narrow-page"><header className="page-heading"><span className="section-kicker">PROVENANCE CATALOG</span><h1>Authoritative data sources</h1><p>Each source runs independently. Coverage, retrieval time, response checksum, and limitations travel with every report.</p></header>
    <div className="source-principles"><article><ShieldCheckmark24Regular/><div><strong>No silent substitution</strong><p>An unavailable provider stays unavailable; it never becomes a low-risk result.</p></div></article><article><Database24Regular/><div><strong>Immutable evidence</strong><p>Report snapshots retain the upstream response checksum and request source.</p></div></article></div>
    <section className="readiness-panel" aria-labelledby="readiness-heading"><div className="section-heading compact"><div><span className="section-kicker">THIS INSTALLATION</span><h2 id="readiness-heading">Source readiness</h2></div></div>
      <p className="quiet-copy">Readiness checks entitlement, required keys, approved schemas, imported datasets, and the most recent report. It does not replace a live source request.</p>
      {readiness.isPending && <p>Checking source readiness…</p>}
      {readiness.isError && <p className="module-warning">Readiness could not be loaded. The report modules still run independently.</p>}
      <div className="readiness-grid">{readiness.data?.map(item => <article key={item.module}><div><strong>{item.title}</strong><span className={`readiness-state ${item.state}`}>{stateLabel(item.state)}</span></div><p>{item.summary}</p>{item.action && <small>{item.action}</small>}</article>)}</div>
    </section>
    <OperationNotice error={providers.error} />
    <section className="source-list">{providers.data?.toSorted((a, b) => a.sortOrder - b.sortOrder).map((source, index) => { const sourceUrl = safeExternalUrl(source.sourceUrl); return <article key={source.module}><span className="source-index">{String(index + 1).padStart(2, '0')}</span><div><span className="section-kicker">{source.group.toUpperCase()} · {source.requiredPlan.toUpperCase()}</span><h2>{source.title} · {source.provider}</h2><p>{source.description}</p><small><strong>Coverage:</strong> {source.coverage} · <strong>Freshness:</strong> {source.freshness}{source.contextRadiusMiles ? ` · ${source.contextRadiusMiles} mi context` : ''}</small><p className="source-disclaimer">{source.disclaimer}</p></div>{sourceUrl && <a href={sourceUrl} target="_blank" rel="noreferrer" aria-label={`Open ${source.provider}`}><Open24Regular /></a>}</article> })}</section>
    <div className="screening-note large"><ShieldCheckmark24Regular/><div><strong>Professional limitation</strong><p>Government and public datasets can be incomplete, generalized, delayed, or revised. Civil Site Intelligence is a preliminary screening aid and does not replace field investigation, surveys, code review, jurisdictional determinations, or professional judgment.</p></div></div>
  </div>
}
