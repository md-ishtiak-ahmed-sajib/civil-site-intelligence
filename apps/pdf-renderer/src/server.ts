import express from 'express'
import { chromium, type Browser } from 'playwright-core'

const port = Number(process.env.PORT ?? 3000)
const maximumConcurrentPages = Number(process.env.MAX_CONCURRENT_PAGES ?? 4)
let activePages = 0
let browser: Browser | undefined

async function getBrowser() {
  if (!browser) browser = await chromium.launch({ headless: true, executablePath: process.env.PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH })
  return browser
}

const app = express()
app.disable('x-powered-by')
app.get('/health', (_request, response) => response.json({ status: 'healthy' }))
app.post('/render', express.text({ type: 'text/html', limit: '8mb' }), async (request, response) => {
  if (typeof request.body !== 'string' || !request.body.startsWith('<!doctype html>')) {
    response.status(400).json({ error: 'A complete HTML document is required.' })
    return
  }
  if (activePages >= maximumConcurrentPages) {
    response.setHeader('Retry-After', '2').status(429).json({ error: 'The renderer is at capacity.' })
    return
  }

  activePages++
  const page = await (await getBrowser()).newPage()
  try {
    await page.route(/^https?:\/\//, route => route.abort('blockedbyclient'))
    await page.setContent(request.body, { waitUntil: 'networkidle', timeout: 20_000 })
    const pdf = await page.pdf({ format: 'Letter', printBackground: true, preferCSSPageSize: true })
    response.type('application/pdf').send(pdf)
  } catch (error) {
    response.status(500).json({ error: error instanceof Error ? error.message : 'PDF rendering failed.' })
  } finally {
    await page.close()
    activePages--
  }
})

const server = app.listen(port)
async function shutdown() {
  server.close()
  await browser?.close()
}
process.on('SIGTERM', () => void shutdown())
process.on('SIGINT', () => void shutdown())
