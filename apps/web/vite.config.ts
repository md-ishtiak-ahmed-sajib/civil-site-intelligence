import { defineConfig, loadEnv, type Plugin } from 'vite'
import react from '@vitejs/plugin-react'
import { VitePWA } from 'vite-plugin-pwa'

// https://vite.dev/config/
function releaseConfiguration(mode: string, validateBuild: boolean): Plugin {
  const env = loadEnv(mode, process.cwd(), '')
  const demo = env.VITE_ENABLE_DEMO_AUTH === 'true'
  const required = ['VITE_API_BASE_URL', 'VITE_AZURE_MAPS_CLIENT_ID', 'VITE_ENTRA_CLIENT_ID', 'VITE_ENTRA_AUTHORITY', 'VITE_ENTRA_ISSUER_HOST', 'VITE_ENTRA_API_SCOPE', 'VITE_PRIVACY_URL', 'VITE_TERMS_URL', 'VITE_SUPPORT_URL', 'VITE_BILLING_MODE']
  const billingMode = env.VITE_BILLING_MODE || (mode === 'production' ? '' : 'beta_grants')
  if (validateBuild && !['disabled', 'beta_grants', 'stripe'].includes(billingMode)) {
    throw new Error('VITE_BILLING_MODE must be disabled, beta_grants, or stripe.')
  }
  if (validateBuild && demo && mode === 'production') {
    let localApi = false
    try { localApi = ['localhost', '127.0.0.1'].includes(new URL(env.VITE_API_BASE_URL).hostname) } catch { /* invalid */ }
    if (!localApi) throw new Error('Demo authentication is permitted only for a production preview that targets a local API.')
  }
  if (validateBuild && !demo && mode === 'production') {
    const invalid = required.filter(name => {
      const value = env[name]
      if (!value) return true
      if (name.endsWith('_URL') || name === 'VITE_API_BASE_URL' || name === 'VITE_ENTRA_AUTHORITY') {
        try { return new URL(value).protocol !== 'https:' } catch { return true }
      }
      if (name === 'VITE_ENTRA_ISSUER_HOST') {
        try { return new URL(`https://${value}`).hostname !== value } catch { return true }
      }
      return false
    })
    if (invalid.length) throw new Error(`Production PWA configuration is missing or not HTTPS: ${invalid.join(', ')}. Use VITE_ENABLE_DEMO_AUTH=true only for local preview builds.`)
  }

  const apiOrigin = env.VITE_API_BASE_URL ? new URL(env.VITE_API_BASE_URL).origin : 'http://localhost:5187'
  const authorityOrigin = env.VITE_ENTRA_AUTHORITY ? new URL(env.VITE_ENTRA_AUTHORITY).origin : 'https://login.microsoftonline.com'
  const staticWebAppConfig = {
    navigationFallback: { rewrite: '/index.html', exclude: ['/api/*', '/*.{css,scss,js,png,gif,ico,jpg,svg,webp,woff,woff2}'] },
    globalHeaders: {
      'Content-Security-Policy': `default-src 'self'; img-src 'self' data: blob: https://atlas.microsoft.com https://*.atlas.microsoft.com; style-src 'self' 'unsafe-inline' https://atlas.microsoft.com; script-src 'self'; connect-src 'self' ${apiOrigin} ${authorityOrigin} https://atlas.microsoft.com https://*.atlas.microsoft.com https://login.microsoftonline.com; frame-src ${authorityOrigin} https://login.microsoftonline.com; worker-src 'self' blob:; frame-ancestors 'none'`,
      'Referrer-Policy': 'no-referrer',
      'X-Content-Type-Options': 'nosniff',
      'Permissions-Policy': 'geolocation=()',
    },
    mimeTypes: { '.webmanifest': 'application/manifest+json', '.geojson': 'application/geo+json' },
  }
  return { name: 'civil-site-release-configuration', generateBundle() { this.emitFile({ type: 'asset', fileName: 'staticwebapp.config.json', source: JSON.stringify(staticWebAppConfig, null, 2) }) } }
}

export default defineConfig(({ command, mode }) => ({
  plugins: [
    releaseConfiguration(mode, command === 'build'),
    react(),
    VitePWA({
      registerType: 'prompt',
      includeAssets: ['favicon.svg', 'icons/icon-192.png', 'icons/icon-512.png'],
      manifest: {
        id: '/app',
        name: 'Civil Site Intelligence',
        short_name: 'Civil Site',
        description: 'Preliminary civil engineering site screening from authoritative public data.',
        start_url: '/app',
        scope: '/',
        display: 'standalone',
        display_override: ['window-controls-overlay', 'standalone'],
        background_color: '#f4f7f5',
        theme_color: '#124734',
        categories: ['productivity', 'business', 'utilities'],
        icons: [
          { src: '/icons/icon-192.png', sizes: '192x192', type: 'image/png', purpose: 'any maskable' },
          { src: '/icons/icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'any maskable' },
        ],
        shortcuts: [
          { name: 'New report', short_name: 'New report', url: '/app/new', icons: [{ src: '/icons/icon-192.png', sizes: '192x192' }] },
          { name: 'Projects', short_name: 'Projects', url: '/app/projects', icons: [{ src: '/icons/icon-192.png', sizes: '192x192' }] },
        ],
      },
      workbox: {
        maximumFileSizeToCacheInBytes: 3 * 1024 * 1024,
        globIgnores: ['**/atlas-*.js', '**/atlas-*.css'],
        navigateFallbackDenylist: [/^\/api\//],
        runtimeCaching: [
          { urlPattern: ({ url }) => url.pathname.startsWith('/api/'), handler: 'NetworkOnly' },
        ],
      },
    }),
  ],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: 'http://localhost:5187', changeOrigin: true },
    },
  },
}))
