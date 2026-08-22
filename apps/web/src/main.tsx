import { StrictMode, useEffect, useMemo, useState } from 'react'
import { createRoot } from 'react-dom/client'
import { FluentProvider } from '@fluentui/react-components'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { BrowserRouter, Route, Routes } from 'react-router-dom'
import { useRegisterSW } from 'virtual:pwa-register/react'
import App from './App'
import { AuthGate } from './components/AuthGate'
import { UpdatePrompt } from './components/UpdatePrompt'
import { PublicDocumentPage } from './pages/PublicDocumentPage'
import { darkTheme, lightTheme } from './theme'
import './index.css'

const queryClient = new QueryClient({ defaultOptions: { queries: { staleTime: 15_000, retry: 1 } } })
export function Root() {
  const [isDark, setDark] = useState(() => localStorage.getItem('csi-theme') === 'dark')
  const { needRefresh: [needRefresh, setNeedRefresh], updateServiceWorker } = useRegisterSW()
  useEffect(() => { localStorage.setItem('csi-theme', isDark ? 'dark' : 'light'); document.documentElement.dataset.theme = isDark ? 'dark' : 'light' }, [isDark])
  const context = useMemo(() => ({ isDark, setDark }), [isDark])
  return <FluentProvider theme={isDark ? darkTheme : lightTheme} className="fluent-root">
    <QueryClientProvider client={queryClient}><BrowserRouter>
      <Routes>
        <Route path="/privacy" element={<PublicDocumentPage documentKey="privacy" />} />
        <Route path="/terms" element={<PublicDocumentPage documentKey="terms" />} />
        <Route path="/support" element={<PublicDocumentPage documentKey="support" />} />
        <Route path="/account-data" element={<PublicDocumentPage documentKey="account-data" />} />
        <Route path="/*" element={<AuthGate><App themeContext={context} /></AuthGate>} />
      </Routes>
      <UpdatePrompt needRefresh={needRefresh} onUpdate={() => void updateServiceWorker(true)} onLater={() => setNeedRefresh(false)} />
    </BrowserRouter></QueryClientProvider>
  </FluentProvider>
}
createRoot(document.getElementById('root')!).render(<StrictMode><Root /></StrictMode>)
