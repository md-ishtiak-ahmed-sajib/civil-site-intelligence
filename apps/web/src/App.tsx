import { lazy, Suspense, type Dispatch, type SetStateAction } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { Shell } from './components/Shell'
const AccountPage = lazy(() => import('./pages/AccountPage').then(module => ({ default: module.AccountPage })))
const ExportsPage = lazy(() => import('./pages/ExportsPage').then(module => ({ default: module.ExportsPage })))
const NewReportPage = lazy(() => import('./pages/NewReportPage').then(module => ({ default: module.NewReportPage })))
const ProjectsPage = lazy(() => import('./pages/ProjectsPage').then(module => ({ default: module.ProjectsPage })))
const ReportPage = lazy(() => import('./pages/ReportPage').then(module => ({ default: module.ReportPage })))
const SourcesPage = lazy(() => import('./pages/SourcesPage').then(module => ({ default: module.SourcesPage })))

export default function App({ themeContext }: { themeContext: { isDark: boolean; setDark: Dispatch<SetStateAction<boolean>> } }) {
  return <Shell theme={themeContext}><Suspense fallback={<div className="center-state" role="status"><h2>Loading workspace</h2><p>Preparing the requested view.</p></div>}><Routes>
    <Route path="/" element={<Navigate to="/app/projects" replace />} />
    <Route path="/app" element={<Navigate to="/app/projects" replace />} />
    <Route path="/app/projects" element={<ProjectsPage />} />
    <Route path="/app/new" element={<NewReportPage />} />
    <Route path="/app/report/:id" element={<ReportPage />} />
    <Route path="/app/sources" element={<SourcesPage />} />
    <Route path="/app/exports" element={<ExportsPage />} />
    <Route path="/app/account" element={<AccountPage />} />
    <Route path="*" element={<Navigate to="/app/projects" replace />} />
  </Routes></Suspense></Shell>
}
