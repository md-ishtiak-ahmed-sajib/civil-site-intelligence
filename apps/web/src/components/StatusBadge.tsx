import { CheckmarkCircle20Filled, DismissCircle20Filled, Info20Filled, Warning20Filled } from '@fluentui/react-icons'
import type { ModuleStatus, ReportStatus } from '../types'

const labels: Record<ModuleStatus | ReportStatus, string> = {
  available: 'Available', no_data: 'No mapped data', outside_coverage: 'Outside coverage',
  temporarily_unavailable: 'Source unavailable', not_entitled: 'Pro plan required', failed: 'Failed',
  queued: 'Queued', running: 'Running', partial: 'Partial report', complete: 'Complete',
}

export function StatusBadge({ status, label }: { status: ModuleStatus | ReportStatus; label?: string }) {
  const style = status === 'available' || status === 'complete' ? 'success'
    : status === 'failed' ? 'error'
      : status === 'temporarily_unavailable' || status === 'partial' ? 'warning' : 'neutral'
  const Icon = style === 'success' ? CheckmarkCircle20Filled : style === 'error' ? DismissCircle20Filled : style === 'warning' ? Warning20Filled : Info20Filled
  return <span className={`status-badge ${style}`}><Icon aria-hidden />{label ?? labels[status]}</span>
}
