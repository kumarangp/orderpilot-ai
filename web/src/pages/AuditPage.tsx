import { Fragment, useState } from 'react'
import { num } from '../api/format'
import type { AuditEntry, AuditSummary } from '../api/types'
import { useApi } from '../hooks/useApi'

const seconds = (ms: number | null | undefined) => (ms == null ? '—' : `${(ms / 1000).toFixed(1)} s`)
const when = (iso: string) =>
  new Date(iso.endsWith('Z') ? iso : `${iso}Z`).toLocaleString('en-CA', { dateStyle: 'short', timeStyle: 'short' })

// Day 7: AI audit dashboard. Everything the AI did, from ai.AuditLog: in-app chat and MCP tool calls.
// Answers "what is the AI doing, how well, how fast, and what does it cost?"
export default function AuditPage() {
  const [days, setDays] = useState(14)
  const [source, setSource] = useState('')
  const [failedOnly, setFailedOnly] = useState(false)
  const [open, setOpen] = useState<number | null>(null)

  const summary = useApi<AuditSummary>(`/audit/summary?days=${days}`)
  const query = new URLSearchParams({ top: '100' })
  if (source) query.set('source', source)
  if (failedOnly) query.set('failedOnly', 'true')
  const entries = useApi<AuditEntry[]>(`/audit/entries?${query}`)

  const s = summary.data
  const failRate = s && s.requests > 0 ? Math.round((s.failed / s.requests) * 1000) / 10 : 0
  const maxDay = Math.max(1, ...(s?.daily ?? []).map((d) => d.succeeded + d.failed))
  const maxTool = Math.max(1, ...(s?.toolUsage ?? []).map((t) => t.count))

  return (
    <main className="wide">
      <div className="page-head">
        <div>
          <h1>AI audit</h1>
          <p className="sub">Every AI request: the in-app chat and tools called by MCP clients such as Claude Code.</p>
        </div>
        <div className="row-actions">
          <label className="inline">Period
            <select className="input" value={days} onChange={(e) => setDays(Number(e.target.value))}>
              <option value={7}>Last 7 days</option><option value={14}>Last 14 days</option>
              <option value={30}>Last 30 days</option><option value={90}>Last 90 days</option>
            </select>
          </label>
          <button type="button" className="btn secondary" onClick={() => { summary.reload(); entries.reload() }}>Refresh</button>
        </div>
      </div>

      {summary.error && <p className="err">{summary.error}</p>}
      <div className="kpis audit-kpis">
        <div className="panel kpi-tile"><span>Requests</span><b>{s ? num(s.requests) : '…'}</b><small>{s?.bySource.map((x) => `${x.name} ${x.count}`).join(' · ')}</small></div>
        <div className="panel kpi-tile"><span>Failed</span><b className={s && s.failed > 0 ? 'bad' : ''}>{s ? num(s.failed) : '…'}</b><small>{failRate}% of requests</small></div>
        <div className="panel kpi-tile"><span>Average time</span><b>{seconds(s?.averageDurationMs)}</b><small>95% finished within {seconds(s?.p95DurationMs)}</small></div>
        <div className="panel kpi-tile"><span>Tokens (chat)</span><b>{s ? num(s.inputTokens + s.outputTokens) : '…'}</b><small>{s ? `${num(s.inputTokens)} in · ${num(s.outputTokens)} out` : ''}</small></div>
      </div>

      <div className="audit-grid">
        <section className="panel chart-panel">
          <h3>Requests per day</h3>
          <div className="daybars" role="img" aria-label="Requests per day, succeeded and failed">
            {s?.daily.map((d) => (
              <div key={d.date} className="daybar" title={`${d.date}: ${d.succeeded} ok, ${d.failed} failed`}>
                <div className="stack">
                  {d.failed > 0 && <div className="seg failed" style={{ height: `${(d.failed / maxDay) * 100}%` }} />}
                  <div className="seg ok" style={{ height: `${(d.succeeded / maxDay) * 100}%` }} />
                </div>
                <small>{d.date.slice(5)}</small>
              </div>
            ))}
          </div>
          <div className="legend"><span><i className="ok" />Succeeded</span><span><i className="failed" />Failed</span></div>
        </section>

        <section className="panel chart-panel">
          <h3>Tools used</h3>
          <div className="hbars">
            {s?.toolUsage.map((t) => (
              <div key={t.name} className="hbar">
                <span><code>{t.name}</code></span>
                <div className="track"><div className="fill" style={{ width: `${(t.count / maxTool) * 100}%` }} /></div>
                <b>{t.count}</b>
              </div>
            ))}
            {s && s.toolUsage.length === 0 && <p className="muted">No tool calls in this period.</p>}
          </div>
        </section>
      </div>

      <section className="panel">
        <div className="toolbar">
          <h3 className="grow-title">Requests</h3>
          <label className="inline">Source
            <select className="input" value={source} onChange={(e) => setSource(e.target.value)}>
              <option value="">All</option>
              {s?.bySource.map((x) => <option key={x.name} value={x.name}>{x.name}</option>)}
            </select>
          </label>
          <label className="check"><input type="checkbox" checked={failedOnly} onChange={(e) => setFailedOnly(e.target.checked)} />Failed only</label>
        </div>
        {entries.error && <p className="err">{entries.error}</p>}
        <div className="scroll">
          <table className="data">
            <thead><tr><th>Time</th><th>Source</th><th>Question / tool call</th><th>Tools</th><th className="num">Tokens</th><th className="num">Time</th><th>Result</th></tr></thead>
            <tbody>
              {entries.data?.map((e) => (
                <Fragment key={e.id}>
                  <tr className="clickable" onClick={() => setOpen(open === e.id ? null : e.id)} aria-expanded={open === e.id}>
                    <td className="muted nowrap">{when(e.createdAtUtc)}</td>
                    <td><span className={`chip ${e.source === 'MCP' ? 'mcp' : 'ai'}`}>{e.source}</span></td>
                    <td className="question">{e.question}</td>
                    <td className="tools">{e.toolsUsed ?? '—'}</td>
                    <td className="num">{e.inputTokens == null ? '—' : num((e.inputTokens ?? 0) + (e.outputTokens ?? 0))}</td>
                    <td className="num">{seconds(e.durationMs)}</td>
                    <td>{e.succeeded ? <span className="chip okc">OK</span> : <span className="chip hold">Failed</span>}</td>
                  </tr>
                  {open === e.id && (
                    <tr className="detail">
                      <td colSpan={7}>
                        <div><b>Question:</b> {e.question}</div>
                        <div><b>Model:</b> {e.model} · <b>Tokens:</b> {e.inputTokens ?? '—'} in, {e.outputTokens ?? '—'} out</div>
                        {e.errorMessage && <div className="err"><b>Error:</b> {e.errorMessage}</div>}
                      </td>
                    </tr>
                  )}
                </Fragment>
              ))}
              {entries.data?.length === 0 && <tr><td colSpan={7} className="muted">No requests match.</td></tr>}
            </tbody>
          </table>
        </div>
      </section>
    </main>
  )
}
