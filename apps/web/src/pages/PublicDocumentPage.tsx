import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import privacyMarkdown from '../../../../docs/legal/privacy-policy.md?raw'
import termsMarkdown from '../../../../docs/legal/terms-of-use-draft.md?raw'
import supportMarkdown from '../../../../docs/legal/support.md?raw'
import accountDataMarkdown from '../../../../docs/legal/account-data.md?raw'

export type PublicDocumentKey = 'privacy' | 'terms' | 'support' | 'account-data'

const documents: Record<PublicDocumentKey, string> = {
  privacy: privacyMarkdown,
  terms: termsMarkdown,
  support: supportMarkdown,
  'account-data': accountDataMarkdown,
}

function inlineMarkdown(value: string): ReactNode[] {
  const nodes: ReactNode[] = []
  const pattern = /(\[([^\]]+)]\(([^)]+)\)|\*\*([^*]+)\*\*|`([^`]+)`)/g
  let cursor = 0
  for (const match of value.matchAll(pattern)) {
    const index = match.index ?? 0
    if (index > cursor) nodes.push(value.slice(cursor, index))
    if (match[2] && match[3]) {
      const href = match[3]
      if (href.startsWith('/')) nodes.push(<Link key={index} to={href}>{match[2]}</Link>)
      else if (/^(https:\/\/|mailto:)/i.test(href)) nodes.push(<a key={index} href={href} rel="noreferrer">{match[2]}</a>)
      else nodes.push(match[2])
    } else if (match[4]) nodes.push(<strong key={index}>{match[4]}</strong>)
    else if (match[5]) nodes.push(<code key={index}>{match[5]}</code>)
    cursor = index + match[0].length
  }
  if (cursor < value.length) nodes.push(value.slice(cursor))
  return nodes
}

function heading(level: number, content: ReactNode[], key: number) {
  if (level === 1) return <h1 key={key}>{content}</h1>
  if (level === 2) return <h2 key={key}>{content}</h2>
  if (level === 3) return <h3 key={key}>{content}</h3>
  return <h4 key={key}>{content}</h4>
}

function renderMarkdown(markdown: string) {
  const lines = markdown.replace(/\r/g, '').split('\n')
  const blocks: ReactNode[] = []
  for (let index = 0; index < lines.length;) {
    const line = lines[index].trim()
    if (!line) { index += 1; continue }
    const headingMatch = /^(#{1,6})\s+(.+)$/.exec(line)
    if (headingMatch) {
      blocks.push(heading(Math.min(headingMatch[1].length, 4), inlineMarkdown(headingMatch[2]), index))
      index += 1
      continue
    }
    if (line.startsWith('>')) {
      const quote: string[] = []
      const key = index
      while (index < lines.length && lines[index].trim().startsWith('>')) {
        quote.push(lines[index].trim().replace(/^>\s?/, ''))
        index += 1
      }
      blocks.push(<blockquote key={key}>{inlineMarkdown(quote.join(' '))}</blockquote>)
      continue
    }
    const unordered = /^[-*]\s+/.test(line)
    const ordered = /^\d+\.\s+/.test(line)
    if (unordered || ordered) {
      const key = index
      const items: string[] = []
      const marker = ordered ? /^\d+\.\s+/ : /^[-*]\s+/
      while (index < lines.length && lines[index].trim()) {
        const current = lines[index].trim()
        if (marker.test(current)) items.push(current.replace(marker, ''))
        else if (items.length > 0 && !/^(#{1,6})\s+/.test(current)) items[items.length - 1] += ` ${current}`
        else break
        index += 1
      }
      const children = items.map((item, itemIndex) => <li key={itemIndex}>{inlineMarkdown(item)}</li>)
      blocks.push(ordered ? <ol key={key}>{children}</ol> : <ul key={key}>{children}</ul>)
      continue
    }
    const paragraph: string[] = []
    const key = index
    while (index < lines.length) {
      const current = lines[index].trim()
      if (!current || /^(#{1,6})\s+/.test(current) || current.startsWith('>') || /^[-*]\s+/.test(current) || /^\d+\.\s+/.test(current)) break
      paragraph.push(current)
      index += 1
    }
    blocks.push(<p key={key}>{inlineMarkdown(paragraph.join(' '))}</p>)
  }
  return blocks
}

export function PublicDocumentPage({ documentKey }: { documentKey: PublicDocumentKey }) {
  return <div className="public-site">
    <header className="public-header">
      <Link to="/app" className="public-brand" aria-label="Civil Site Intelligence application">
        <img src="/icons/icon.svg" alt=""/><span><strong>Civil Site Intelligence</strong><small>Preliminary U.S. site screening</small></span>
      </Link>
      <nav aria-label="Legal and support navigation">
        <Link to="/privacy">Privacy</Link><Link to="/terms">Terms</Link><Link to="/support">Support</Link><Link to="/account-data">Account data</Link>
      </nav>
    </header>
    <main className="public-document"><article>{renderMarkdown(documents[documentKey])}</article></main>
    <footer className="public-footer"><span>Civil Site Intelligence is preliminary screening only.</span><Link to="/app">Open application</Link></footer>
  </div>
}
