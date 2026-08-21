import { useQuery } from '@tanstack/react-query'
import { Database24Regular, Open24Regular, ShieldCheckmark24Regular } from '@fluentui/react-icons'
import { api } from '../api'
import { safeExternalUrl } from '../urlSafety'

export function SourcesPage() {
  const providers = useQuery({ queryKey: ['providers'], queryFn: api.getProviders })
  return <div className="page-stack narrow-page"><header className="page-heading"><span className="section-kicker">PROVENANCE CATALOG</span><h1>Authoritative data sources</h1><p>Each source runs independently. Coverage, retrieval time, response checksum, and limitations travel with every report.</p></header>
    <div className="source-principles"><article><ShieldCheckmark24Regular/><div><strong>No silent substitution</strong><p>An unavailable provider stays unavailable; it never becomes a low-risk result.</p></div></article><article><Database24Regular/><div><strong>Immutable evidence</strong><p>Report snapshots retain the upstream response checksum and request source.</p></div></article></div>
    <section className="source-list">{providers.data?.sort((a, b) => a.sortOrder - b.sortOrder).map((source, index) => { const sourceUrl = safeExternalUrl(source.sourceUrl); return <article key={source.module}><span className="source-index">{String(index + 1).padStart(2, '0')}</span><div><span className="section-kicker">{source.group.toUpperCase()} · {source.requiredPlan.toUpperCase()}</span><h2>{source.title} · {source.provider}</h2><p>{source.description}</p><small><strong>Coverage:</strong> {source.coverage} · <strong>Freshness:</strong> {source.freshness}{source.contextRadiusMiles ? ` · ${source.contextRadiusMiles} mi context` : ''}</small><p className="source-disclaimer">{source.disclaimer}</p></div>{sourceUrl && <a href={sourceUrl} target="_blank" rel="noreferrer" aria-label={`Open ${source.provider}`}><Open24Regular /></a>}</article> })}</section>
    <div className="screening-note large"><ShieldCheckmark24Regular/><div><strong>Professional limitation</strong><p>Government and public datasets can be incomplete, generalized, delayed, or revised. Civil Site Intelligence is a preliminary screening aid and does not replace field investigation, surveys, code review, jurisdictional determinations, or professional judgment.</p></div></div>
  </div>
}
