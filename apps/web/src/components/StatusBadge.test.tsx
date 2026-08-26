import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { StatusBadge } from './StatusBadge'

describe('StatusBadge', () => {
  it('distinguishes missing data from source failure', () => {
    const { rerender } = render(<StatusBadge status="no_data" />)
    expect(screen.getByText('No mapped data')).toBeInTheDocument()
    rerender(<StatusBadge status="temporarily_unavailable" />)
    expect(screen.getByText('Source unavailable')).toBeInTheDocument()
  })

  it('uses explicit complete copy', () => {
    render(<StatusBadge status="complete" />)
    expect(screen.getByText('Complete')).toBeInTheDocument()
  })

  it('describes entitlement as a plan requirement', () => {
    render(<StatusBadge status="not_entitled" />)
    expect(screen.getByText('Pro plan required')).toBeInTheDocument()
  })

  it('supports snapshot-specific status copy without changing the status', () => {
    render(<StatusBadge status="not_entitled" label="Not included in this snapshot" />)
    expect(screen.getByText('Not included in this snapshot')).toBeInTheDocument()
  })
})
