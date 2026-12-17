import type { ReactNode } from 'react'

interface StatusCardProps {
  title: string
  loading: boolean
  error: string | null
  onRetry: () => void
  children: ReactNode
}

// Presentational component: it receives everything through props and owns no data.
export function StatusCard({ title, loading, error, onRetry, children }: StatusCardProps) {
  const state = loading ? 'checking' : error ? 'failed' : 'ok'
  return (
    <section className="card">
      <header>
        <h2>{title}</h2>
        <span className={`pill ${state}`}>
          {state === 'checking' ? 'Checking…' : state === 'failed' ? 'Failed' : 'Connected'}
        </span>
      </header>
      {error ? <p className="error">{error}</p> : !loading && children}
      <button onClick={onRetry} disabled={loading}>
        Check again
      </button>
    </section>
  )
}

export function Row({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div className="row">
      <span>{label}</span>
      <b>{value}</b>
    </div>
  )
}
