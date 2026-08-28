import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Button, Input } from '@fluentui/react-components'
import { Link } from 'react-router-dom'
import { Add20Regular, ArrowRight20Regular, Delete20Regular, DocumentAdd24Regular, Edit20Regular, Folder24Regular, ShieldCheckmark24Regular } from '@fluentui/react-icons'
import { api } from '../api'
import { StatusBadge } from '../components/StatusBadge'
import { OperationNotice } from '../components/OperationNotice'

export function ProjectsPage() {
  const queryClient = useQueryClient()
  const [projectName, setProjectName] = useState('')
  const reports = useQuery({ queryKey: ['reports'], queryFn: api.listReports })
  const projects = useQuery({ queryKey: ['projects'], queryFn: api.listProjects })
  const usage = useQuery({ queryKey: ['usage'], queryFn: api.getUsage })
  const refreshWorkspace = async () => { await Promise.all([queryClient.invalidateQueries({ queryKey: ['projects'] }), queryClient.invalidateQueries({ queryKey: ['reports'] }), queryClient.invalidateQueries({ queryKey: ['usage'] })]) }
  const createProject = useMutation({ mutationFn: api.createProject, onSuccess: async () => { setProjectName(''); await refreshWorkspace() } })
  const renameProject = useMutation({ mutationFn: ({ id, name }: { id: string; name: string }) => api.updateProject(id, name), onSuccess: refreshWorkspace })
  const deleteProject = useMutation({ mutationFn: api.deleteProject, onSuccess: refreshWorkspace })
  const recent = reports.data?.slice(0, 5) ?? []
  const workspaceError = createProject.error ?? renameProject.error ?? deleteProject.error ?? projects.error ?? reports.error ?? usage.error
  const betaAllowance = usage.data?.commerceMode === 'beta_grants' && usage.data.plan === 'pro'
  const reportsUnlimited = usage.data?.reportsUnlimited === true
  const projectsUnlimited = usage.data?.projectsUnlimited === true
  return <div className="page-stack">
    <section className="hero-panel">
      <div><span className="section-kicker">PRELIMINARY SITE SCREENING</span><h1>Know the site before<br />the field visit.</h1><p>Turn a U.S. location into a sourced civil screening report—terrain, flood, soil, water, environmental, and infrastructure evidence in one place.</p><Link to="/app/new" className="primary-link"><DocumentAdd24Regular /> Start a new report</Link></div>
      <div className="hero-visual" aria-hidden><span className="contour one"/><span className="contour two"/><span className="contour three"/><div className="hero-pin"><ShieldCheckmark24Regular /></div><div className="signal-card"><span>15</span><small>authoritative<br />data modules</small></div></div>
    </section>
    <section className="metric-row" aria-label="Workspace summary">
      <article><span>REPORT ALLOWANCE</span><strong>{usage.data ? reportsUnlimited ? `${usage.data.reportsUsed} used` : `${usage.data.reportsUsed} / ${usage.data.reportLimit}` : '—'}</strong><small>{reportsUnlimited ? 'Unlimited private beta allowance' : usage.data?.billingStatus === 'development' ? 'Local test period' : betaAllowance ? 'Monthly beta allowance' : usage.data?.plan === 'pro' ? 'Current access period' : 'This calendar month'}</small>{!reportsUnlimited && <div className="mini-progress"><i style={{ width: usage.data ? `${Math.min(100, usage.data.reportsUsed / usage.data.reportLimit * 100)}%` : 0 }} /></div>}</article>
      <article><span>ACTIVE PROJECTS</span><strong>{projects.data?.length ?? '—'}</strong><small>{usage.data ? projectsUnlimited ? 'Unlimited private beta projects' : `${Math.max(0, usage.data.projectLimit - usage.data.projectsUsed)} spaces remaining` : 'Loading workspace'}</small></article>
      <article><span>DATA PROVENANCE</span><strong>Evidence recorded</strong><small>Provider and retrieval details are retained for returned observations</small></article>
    </section>
    <OperationNotice error={workspaceError} />
    <section className="content-panel">
      <div className="section-heading compact"><div><span className="section-kicker">CLOUD WORKSPACE</span><h2>Projects</h2></div><form className="project-create" onSubmit={event => { event.preventDefault(); if (projectName.trim()) createProject.mutate(projectName.trim()) }}><Input aria-label="New project name" value={projectName} maxLength={80} placeholder="New project name" onChange={(_, data) => setProjectName(data.value)}/><Button type="submit" icon={<Add20Regular/>} disabled={!projectName.trim() || createProject.isPending}>Add project</Button></form></div>
      <div className="project-grid">{projects.data?.map(project => { const count = reports.data?.filter(report => report.projectId === project.id).length ?? 0; return <article key={project.id}><span className="project-folder"><Folder24Regular/></span><div><strong>{project.name}</strong><p>{count} report{count === 1 ? '' : 's'} · Updated {new Date(project.updatedAt).toLocaleDateString()}</p></div><div className="project-actions"><Button appearance="subtle" icon={<Edit20Regular/>} aria-label={`Rename ${project.name}`} onClick={() => { const name = window.prompt('Rename project', project.name)?.trim(); if (name && name !== project.name) renameProject.mutate({ id: project.id, name }) }}/><Button appearance="subtle" icon={<Delete20Regular/>} aria-label={`Delete ${project.name}`} onClick={() => { if (window.confirm(`Delete ${project.name} and all of its report snapshots?`)) deleteProject.mutate(project.id) }}/></div></article> })}</div>
    </section>
    <section className="content-panel">
      <div className="section-heading"><div><span className="section-kicker">LATEST ACTIVITY</span><h2>Recent reports</h2></div><Link to="/app/new" className="secondary-link">New report <ArrowRight20Regular /></Link></div>
      {reports.isLoading ? <div className="skeleton-list"><i/><i/><i/></div> : recent.length === 0 ? <div className="empty-state"><Folder24Regular /><h3>Your workspace is ready</h3><p>Create the first screening report. A Quick reports project will be created automatically.</p><Link to="/app/new" className="primary-link">Create first report</Link></div> : <div className="report-list">
        {recent.map(report => <Link to={`/app/report/${report.id}`} key={report.id} className="report-row">
          <div className="location-glyph"><span /></div><div className="report-main"><strong>{report.site.normalizedAddress || `${report.site.latitude.toFixed(5)}, ${report.site.longitude.toFixed(5)}`}</strong><span>{report.site.radiusMiles} mi radius · {new Date(report.createdAt).toLocaleString()} · ID {report.id.slice(0, 8).toUpperCase()}{report.derivedFromReportId ? ` · Source retry from ${report.derivedFromReportId.slice(0, 8).toUpperCase()}` : ''}</span></div><StatusBadge status={report.status}/><span className="module-count">{Object.keys(report.modules).length}<small>modules</small></span><ArrowRight20Regular />
        </Link>)}
      </div>}
    </section>
  </div>
}
