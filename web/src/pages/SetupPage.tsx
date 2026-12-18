import type { AiStatus, DbStatus } from '../api/types'
import { Row, StatusCard } from '../components/StatusCard'
import { useApi } from '../hooks/useApi'

// Day 1 screen: proves the three layers talk to each other.
// React (5173) -> ASP.NET Core Web API (5080) -> SQL Server + Gemini
export default function SetupPage() {
  const db = useApi<DbStatus>('/system/db')
  const ai = useApi<AiStatus>('/system/ai')

  return (
    <main>
      <h1>OrderPilot AI</h1>
      <p className="sub">Day 1 setup check: React → .NET Web API → SQL Server and Gemini</p>

      <div className="grid">
        <StatusCard title="SQL Server" loading={db.loading} error={db.error} onRetry={db.reload}>
          {db.data && (
            <>
              <Row label="Customers" value={db.data.customers.toLocaleString()} />
              <Row label="Sales orders" value={db.data.orders.toLocaleString()} />
              <Row label="Stock items" value={db.data.stockItems.toLocaleString()} />
              <Row label="Latest order date" value={db.data.latestOrderDate.slice(0, 10)} />
              <Row label="AI login is read-only" value={db.data.readOnlyLogin ? 'Yes' : 'No: fix the login!'} />
              <Row label="OrderPilot database" value={db.data.orderPilotDbReady ? 'Ready' : 'Missing tables'} />
            </>
          )}
        </StatusCard>

        <StatusCard title="AI provider" loading={ai.loading} error={ai.error} onRetry={ai.reload}>
          {ai.data && (
            <>
              <Row label="Provider" value={ai.data.provider} />
              <Row label="Model" value={ai.data.model} />
              <Row label="Reply" value={ai.data.reply} />
              <Row label="Response time" value={`${ai.data.durationMs.toLocaleString()} ms`} />
              <Row label="Tokens" value={ai.data.totalTokens ?? 'n/a'} />
            </>
          )}
        </StatusCard>
      </div>
    </main>
  )
}
