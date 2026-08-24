import { InteractionRequiredAuthError, PublicClientApplication, type AccountInfo } from '@azure/msal-browser'

const clientId = import.meta.env.VITE_ENTRA_CLIENT_ID as string | undefined
const authority = import.meta.env.VITE_ENTRA_AUTHORITY as string | undefined
const issuerHost = import.meta.env.VITE_ENTRA_ISSUER_HOST as string | undefined
const apiScope = import.meta.env.VITE_ENTRA_API_SCOPE as string | undefined
export const isAuthenticationConfigured = Boolean(clientId && authority && issuerHost && apiScope)
export const isDemoAuthenticationEnabled = import.meta.env.MODE === 'development' || import.meta.env.VITE_ENABLE_DEMO_AUTH === 'true'

const knownAuthorities = authority && issuerHost
  ? [...new Set([new URL(authority).hostname, issuerHost])]
  : []

const client = isAuthenticationConfigured ? new PublicClientApplication({
  auth: {
    clientId: clientId!,
    authority: authority!,
    redirectUri: (import.meta.env.VITE_ENTRA_REDIRECT_URI as string | undefined) ?? `${window.location.origin}/app`,
    postLogoutRedirectUri: `${window.location.origin}/app`,
    knownAuthorities,
  },
  cache: { cacheLocation: 'sessionStorage' },
}) : undefined

let initialization: Promise<void> | undefined
export async function initializeAuthentication() {
  if (!client) return
  initialization ??= (async () => {
    await client.initialize()
    const response = await client.handleRedirectPromise()
    if (response?.account) client.setActiveAccount(response.account)
    else if (!client.getActiveAccount()) client.setActiveAccount(client.getAllAccounts()[0] ?? null)
  })()
  await initialization
}

export async function signIn() {
  if (!client) return
  await initializeAuthentication()
  await client.loginRedirect({ scopes: [apiScope!] })
}

export async function signOut() {
  if (!client) return
  await initializeAuthentication()
  await client.logoutRedirect({ account: client.getActiveAccount() ?? undefined })
}

export async function getAccessToken() {
  if (!client) return undefined
  await initializeAuthentication()
  const account = client.getActiveAccount()
  if (!account) return undefined
  try {
    return (await client.acquireTokenSilent({ account, scopes: [apiScope!] })).accessToken
  } catch (error) {
    if (error instanceof InteractionRequiredAuthError) {
      await client.acquireTokenRedirect({ account, scopes: [apiScope!] })
      return undefined
    }
    throw error
  }
}

export function getCurrentAccount(): AccountInfo | undefined {
  return client?.getActiveAccount() ?? undefined
}

export async function getApiHeaders(): Promise<Record<string, string>> {
  const token = await getAccessToken()
  if (token) return { Authorization: `Bearer ${token}` }
  if (isDemoAuthenticationEnabled) return { 'X-User-Id': 'demo-user' }
  throw new Error('Secure sign-in is not configured for this build.')
}
