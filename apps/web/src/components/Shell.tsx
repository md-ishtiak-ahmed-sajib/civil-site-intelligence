import type { Dispatch, ReactNode, SetStateAction } from 'react'
import { NavLink, useLocation } from 'react-router-dom'
import {
  ArrowDownload24Regular, Database24Regular, DocumentAdd24Regular, Folder24Regular,
  Person24Regular, WeatherMoon24Regular, WeatherSunny24Regular, WifiOff20Regular,
} from '@fluentui/react-icons'
import { useQuery } from '@tanstack/react-query'
import { api } from '../api'
import { getCurrentAccount } from '../auth'
import { useOnlineStatus } from '../hooks/useOnlineStatus'

const nav = [
  { to: '/app/projects', label: 'Projects', icon: Folder24Regular },
  { to: '/app/new', label: 'New report', icon: DocumentAdd24Regular },
  { to: '/app/sources', label: 'Data sources', icon: Database24Regular },
  { to: '/app/exports', label: 'Exports', icon: ArrowDownload24Regular },
  { to: '/app/account', label: 'Account', icon: Person24Regular },
]

export function Shell({ children, theme }: { children: ReactNode; theme: { isDark: boolean; setDark: Dispatch<SetStateAction<boolean>> } }) {
  const location = useLocation()
  const isOnline = useOnlineStatus()
  const usage = useQuery({ queryKey: ['usage'], queryFn: api.getUsage })
  const account = getCurrentAccount()
  const developerBeta = usage.data?.commerceMode === 'beta_grants' && usage.data?.entitlementSource === 'beta_developer' && usage.data?.plan === 'pro'
  const invitedBeta = usage.data?.commerceMode === 'beta_grants' && usage.data?.entitlementSource === 'beta_grant' && usage.data?.plan === 'pro'
  const unlimitedDeveloperBeta = developerBeta && usage.data?.reportsUnlimited === true
  const displayName = account?.name ?? 'Demo Consultant'
  const initials = displayName.split(/\s+/).map(value => value[0]).join('').slice(0, 2).toUpperCase()
  const current = location.pathname.startsWith('/app/report/')
    ? 'Site report'
    : nav.find(item => location.pathname.startsWith(item.to))?.label ?? 'Projects'
  return <div className="app-shell">
    <aside className="side-rail">
      <NavLink to="/app/projects" className="brand" aria-label="Civil Site Intelligence home">
        <img src="/icons/icon.svg" alt="" /><span><strong>Civil Site</strong><small>Intelligence</small></span>
      </NavLink>
      <nav aria-label="Primary navigation">
        {nav.map(item => <NavLink key={item.to} to={item.to} aria-label={item.label} className={({ isActive }) => isActive ? 'nav-item active' : 'nav-item'}>
          <item.icon aria-hidden /><span>{item.label}</span>
        </NavLink>)}
      </nav>
      <div className="rail-footer">
        <div className="plan-tile"><span>{usage.data?.billingStatus === 'development' ? 'LOCAL PRO TEST' : developerBeta ? 'DEVELOPER BETA PRO' : invitedBeta ? 'PRIVATE BETA ACCESS' : usage.data?.plan === 'pro' ? 'PRO PLAN' : 'FREE PLAN'}</span><strong>{unlimitedDeveloperBeta ? 'Unlimited private beta allowance' : developerBeta || invitedBeta ? `Monthly beta allowance · ${usage.data?.reportLimit ?? 25} reports` : `${usage.data?.reportLimit ?? 2} reports / period`}</strong><NavLink to="/app/account">View plan</NavLink></div>
        <div className="profile"><span className="avatar">{initials}</span><span><strong>{displayName}</strong><small>Individual workspace</small></span></div>
      </div>
    </aside>
    <div className="workspace">
      <header className="top-bar">
        <div><span className="eyebrow">WORKSPACE</span><strong>{current}</strong></div>
        <div className="top-actions">
          {!isOnline && <span className="offline-indicator"><WifiOff20Regular /> Offline</span>}
          <button className="icon-button" onClick={() => theme.setDark(value => !value)} aria-label={theme.isDark ? 'Use light theme' : 'Use dark theme'}>
            {theme.isDark ? <WeatherSunny24Regular /> : <WeatherMoon24Regular />}
          </button>
        </div>
      </header>
      <main className="main-content">{children}</main>
    </div>
  </div>
}
