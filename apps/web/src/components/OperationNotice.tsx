import { DismissCircle20Filled, Info20Filled } from '@fluentui/react-icons'
import { ApiError } from '../api'

export function OperationNotice({
  error,
  message,
  kind = 'error',
}: {
  error?: unknown
  message?: string
  kind?: 'error' | 'status'
}) {
  if (!error && !message) return null
  const apiError = error instanceof ApiError ? error : undefined
  const text = message ?? apiError?.message ?? 'The operation could not be completed. Please try again.'
  const Icon = kind === 'error' ? DismissCircle20Filled : Info20Filled
  return <div className={`operation-notice ${kind}`} role={kind === 'error' ? 'alert' : 'status'} aria-live={kind === 'error' ? 'assertive' : 'polite'}>
    <Icon aria-hidden />
    <span>{text}{apiError?.correlationId && <small> Reference: {apiError.correlationId}</small>}</span>
  </div>
}
