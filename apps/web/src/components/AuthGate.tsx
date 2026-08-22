import { useEffect, useState, type ReactNode } from 'react'
import { Button, Spinner } from '@fluentui/react-components'
import { BuildingGovernment24Regular, ShieldKeyhole24Regular } from '@fluentui/react-icons'
import { getCurrentAccount, initializeAuthentication, isAuthenticationConfigured, isDemoAuthenticationEnabled, signIn } from '../auth'

export function AuthGate({ children }: { children: ReactNode }) {
  const [state, setState] = useState<'loading' | 'signed-in' | 'signed-out' | 'failed'>(isAuthenticationConfigured ? 'loading' : isDemoAuthenticationEnabled ? 'signed-in' : 'failed')
  useEffect(() => {
    if (!isAuthenticationConfigured) return
    initializeAuthentication()
      .then(() => setState(getCurrentAccount() ? 'signed-in' : 'signed-out'))
      .catch(() => setState('failed'))
  }, [])

  if (state === 'signed-in') return children
  if (state === 'loading') return <main className="auth-screen"><Spinner label="Preparing secure sign-in" /></main>
  return <main className="auth-screen"><section className="auth-card"><span className="auth-mark"><BuildingGovernment24Regular /></span><span className="section-kicker">CIVIL SITE INTELLIGENCE</span><h1>Preliminary site evidence, in one workspace.</h1><p>Sign in with your email or Microsoft identity to access projects and immutable report snapshots.</p>{state === 'failed' && <p className="form-error">Authentication could not be initialized. Check the Entra application configuration.</p>}<Button appearance="primary" size="large" icon={<ShieldKeyhole24Regular />} onClick={() => void signIn()}>Sign in securely</Button><small>Preliminary screening only—not a survey, design, flood determination, or professional advice.</small></section></main>
}
