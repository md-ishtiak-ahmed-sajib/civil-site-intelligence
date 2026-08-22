import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { UpdatePrompt } from './UpdatePrompt'

describe('UpdatePrompt', () => {
  it('does not interrupt an active report before an update is ready', () => {
    render(<UpdatePrompt needRefresh={false} onUpdate={vi.fn()} onLater={vi.fn()} />)
    expect(screen.queryByText('Update ready')).not.toBeInTheDocument()
  })

  it('requires the user to choose update now or later', () => {
    const update = vi.fn()
    const later = vi.fn()
    render(<UpdatePrompt needRefresh onUpdate={update} onLater={later} />)
    fireEvent.click(screen.getByRole('button', { name: 'Later' }))
    expect(later).toHaveBeenCalledOnce()
    expect(update).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: 'Update now' }))
    expect(update).toHaveBeenCalledOnce()
  })
})
