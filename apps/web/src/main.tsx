import { StrictMode, useEffect, useMemo, useState } from 'react'
import { createRoot } from 'react-dom/client'
import { FluentProvider } from '@fluentui/react-components'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { BrowserRouter } from 'react-router-dom'
import { useRegisterSW } from 'virtual:pwa-register/react'
import App from './App'
import { AuthGate } from './components/AuthGate'
import { UpdatePrompt } from './components/UpdatePrompt'
import { darkTheme, lightTheme } from './theme'
import './index.css'
import 'azure-maps-control/dist/atlas.min.css'

const queryClient = new QueryClient({ defaultOptions: { queries: { staleTime: 15_000, retry: 1 } } })
export function Root() {
  const [isDark, setDark] = useState(() => localStorage.getItem('csi-theme') === 'dark')
  const { needRefresh: [needRefresh, setNeedRefresh], updateServiceWorker } = useRegisterSW()
  useEffect(() => { localStorage.setItem('csi-theme', isDark ? 'dark' : 'light'); document.documentElement.dataset.theme = isDark ? 'dark' : 'light' }, [isDark])
  const context = useMemo(() => ({ isDark, setDark }), [isDark])
  return <FluentProvider theme={isDark ? darkTheme : lightTheme} className="fluent-root">
    <QueryClientProvider client={queryClient}><AuthGate><BrowserRouter>
      <App themeContext={context} />
      <UpdatePrompt needRefresh={needRefresh} onUpdate={() => void updateServiceWorker(true)} onLater={() => setNeedRefresh(false)} />
    </BrowserRouter></AuthGate></QueryClientProvider>
  </FluentProvider>
}
createRoot(document.getElementById('root')!).render(<StrictMode><Root /></StrictMode>)
