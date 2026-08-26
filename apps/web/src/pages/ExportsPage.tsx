import { useMutation, useQuery } from '@tanstack/react-query'
import { ArrowDownload24Regular, Cloud24Regular, DocumentPdf24Regular, Save24Regular } from '@fluentui/react-icons'
import { Link } from 'react-router-dom'
import { api } from '../api'
import { offlineReports } from '../offline'
import { StatusBadge } from '../components/StatusBadge'
import { OperationNotice } from '../components/OperationNotice'

export function ExportsPage() {
  const reports = useQuery({ queryKey: ['reports'], queryFn: api.listReports })
  const offline = useQuery({ queryKey: ['offline-reports'], queryFn: offlineReports.list })
  const usage = useQuery({ queryKey: ['usage'], queryFn: api.getUsage })
  const download = useMutation({ mutationFn: ({ path, name }: { path: string; name: string }) => api.download(path, name) })
  return <div className="page-stack"><header className="page-heading"><span className="section-kicker">DELIVERABLES</span><h1>Reports and offline copies</h1><p>PDF is available on both plans. Structured CSV and GeoJSON exports are enabled for Pro accounts.</p></header>
    <div className="export-summary"><article><DocumentPdf24Regular/><strong>PDF</strong><span>US Letter evidence report</span></article><article><ArrowDownload24Regular/><strong>CSV + GeoJSON</strong><span>Pro structured exports</span></article><article><Save24Regular/><strong>{offline.data?.length ?? 0} offline</strong><span>Saved on this device</span></article></div>
    <OperationNotice error={reports.error ?? offline.error ?? usage.error ?? download.error} />
    <section className="content-panel"><div className="section-heading"><div><span className="section-kicker">CLOUD REPORTS</span><h2>Available exports</h2></div></div><div className="report-list">{reports.data?.map(report => <div className="report-row export-report-row" key={report.id}><Cloud24Regular className="row-icon"/><div className="report-main"><Link to={`/app/report/${report.id}`}><strong>{report.site.normalizedAddress || `${report.site.latitude.toFixed(5)}, ${report.site.longitude.toFixed(5)}`}</strong></Link><span>{new Date(report.createdAt).toLocaleString()} · {report.site.radiusMiles} mi radius · ID {report.id.slice(0, 8).toUpperCase()}{report.derivedFromReportId ? ` · Retry of ${report.derivedFromReportId.slice(0, 8).toUpperCase()}` : ''}</span></div><StatusBadge status={report.status}/><div className="export-actions"><button className="download-button" disabled={download.isPending} onClick={() => download.mutate({ path: `/api/v1/reports/${report.id}/pdf`, name: `civil-site-${report.id.slice(0, 8)}.pdf` })}><DocumentPdf24Regular/> PDF</button>{usage.data?.plan === 'pro' && <><button className="download-button" disabled={download.isPending} onClick={() => download.mutate({ path: `/api/v1/reports/${report.id}/exports/csv`, name: `civil-site-${report.id.slice(0, 8)}.csv` })}>CSV</button><button className="download-button" disabled={download.isPending} onClick={() => download.mutate({ path: `/api/v1/reports/${report.id}/exports/geojson`, name: `civil-site-${report.id.slice(0, 8)}.geojson` })}>GeoJSON</button></>}</div></div>)}</div></section>
  </div>
}
