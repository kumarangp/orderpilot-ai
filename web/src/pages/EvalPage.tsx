import { Fragment, useEffect, useMemo, useState } from 'react'
import { postJson } from '../api/client'
import { num } from '../api/format'
import type { EvalCaseInfo, EvalRunDetails, EvalRunSummary } from '../api/types'
import { useApi } from '../hooks/useApi'

const when = (iso: string) =>
  new Date(iso.endsWith('Z') ? iso : `${iso}Z`).toLocaleString('en-CA', { dateStyle: 'short', timeStyle: 'short' })
const pct = (a: number, b: number) => (b === 0 ? 0 : Math.round((a / b) * 100))

// Day 9: AI evaluation. Asks the real AI a fixed set of questions and grades what it did:
// right tools, grounded answers, cited policies, drafts only, guard-rails. "It works" becomes a score.
export default function EvalPage() {
  const cases = useApi<EvalCaseInfo[]>('/eval/cases')
  const runs = useApi<EvalRunSummary[]>('/eval/runs')
  const [selected, setSelected] = useState<number | null>(null)
  const [open, setOpen] = useState<string | null>(null)
  const [starting, setStarting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const runId = selected ?? runs.data?.[0]?.runId ?? null
  const details = useApi<EvalRunDetails>(runId ? `/eval/runs/${runId}` : null)
  const run = details.data?.run
  const running = run?.status === 'Running'

  // While a run is going, poll every 3 seconds so results appear one by one.
  const { reload: reloadDetails } = details
  const { reload: reloadRuns } = runs
  useEffect(() => {
    if (!running) return
    const t = setInterval(() => { reloadDetails(); reloadRuns() }, 3000)
    return () => clearInterval(t)
  }, [running, reloadDetails, reloadRuns])

  const start = async () => {
    setStarting(true); setError(null)
    try {
      const r = await postJson<EvalRunSummary>('/eval/runs', {})
      setSelected(r.runId)
      runs.reload()
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))
    } finally {
      setStarting(false)
    }
  }

  // Results by case id, so not-yet-run cases still show as "waiting".
  const byCase = useMemo(() => new Map(details.data?.results.map((r) => [r.caseId, r])), [details.data])
  const results = details.data?.results ?? []
  const categories = useMemo(() => {
    const m = new Map<string, { total: number; passed: number }>()
    for (const r of results) {
      const x = m.get(r.category) ?? { total: 0, passed: 0 }
      m.set(r.category, { total: x.total + 1, passed: x.passed + (r.passed ? 1 : 0) })
    }
    return [...m.entries()]
  }, [results])
  const avgSec = results.length ? results.reduce((t, r) => t + r.durationMs, 0) / results.length / 1000 : null
  const tokens = results.reduce((t, r) => t + (r.tokens ?? 0), 0)

  return (
    <main className="wide">
      <div className="page-head">
        <div>
          <h1>AI evaluation</h1>
          <p className="sub">{cases.data?.length ?? '…'} test questions asked to the real AI and graded automatically: right tools, grounded answers, cited policies, drafts only, guard-rails.</p>
        </div>
        <div className="row-actions">
          {runs.data && runs.data.length > 0 && (
            <label className="inline">Run
              <select className="input" value={runId ?? ''} onChange={(e) => setSelected(Number(e.target.value))}>
                {runs.data.map((r) => (
                  <option key={r.runId} value={r.runId}>#{r.runId} · {when(r.startedAtUtc)} · {r.passed}/{r.total}{r.status !== 'Completed' ? ` · ${r.status}` : ''}</option>
                ))}
              </select>
            </label>
          )}
          <button type="button" className="btn" disabled={starting || running} onClick={() => void start()}>
            {running ? 'Running…' : starting ? 'Starting…' : 'Run evaluation'}
          </button>
        </div>
      </div>
      {error && <p className="err">{error}</p>}
      {!runId && runs.data && <div className="panel pad-box">No runs yet. A run takes about 3–4 minutes on the free AI tier (it pauses between questions).</div>}

      {run && (
        <>
          <div className="kpis audit-kpis">
            <div className="panel kpi-tile"><span>Score</span><b className={run.passed === run.done && run.done > 0 ? 'good' : ''}>{run.passed}/{run.done}</b><small>{pct(run.passed, run.done)}% passed{running ? ` · ${run.done} of ${run.total} done` : ''}</small></div>
            <div className="panel kpi-tile"><span>Average time</span><b>{avgSec == null ? '—' : `${avgSec.toFixed(1)} s`}</b><small>per question, tool calls included</small></div>
            <div className="panel kpi-tile"><span>Tokens</span><b>{num(tokens)}</b><small>whole run</small></div>
            <div className="panel kpi-tile"><span>Model</span><b className="model">{run.model}</b><small>{run.status} · {when(run.startedAtUtc)}</small></div>
          </div>
          {running && <div className="progress" role="progressbar" aria-valuenow={run.done} aria-valuemax={run.total}><div style={{ width: `${pct(run.done, run.total)}%` }} /></div>}

          {categories.length > 0 && (
            <div className="cat-row">
              {categories.map(([name, x]) => (
                <span key={name} className={`chip ${x.passed === x.total ? 'okc' : 'hold'}`}>{name} {x.passed}/{x.total}</span>
              ))}
            </div>
          )}
        </>
      )}

      <section className="panel" style={{ marginTop: 16 }}>
        <div className="scroll">
          <table className="data">
            <thead><tr><th>Result</th><th>Category</th><th>Question</th><th>Tools called</th><th className="num">Time</th><th className="num">Tokens</th></tr></thead>
            <tbody>
              {cases.data?.map((c) => {
                const r = byCase.get(c.id)
                return (
                  <Fragment key={c.id}>
                    <tr className="clickable" onClick={() => setOpen(open === c.id ? null : c.id)} aria-expanded={open === c.id}>
                      <td>{r ? (r.passed ? <span className="chip okc">Pass</span> : <span className="chip hold">Fail</span>) : <span className="chip">{running ? 'Waiting' : '—'}</span>}</td>
                      <td className="nowrap">{c.category}</td>
                      <td className="question">{c.question}</td>
                      <td className="tools">{r ? (r.tools.join(', ') || 'none') : ''}</td>
                      <td className="num">{r ? `${(r.durationMs / 1000).toFixed(1)} s` : ''}</td>
                      <td className="num">{r?.tokens ? num(r.tokens) : ''}</td>
                    </tr>
                    {open === c.id && (
                      <tr className="detail">
                        <td colSpan={6}>
                          <div className="eval-detail">
                            <div><b>Question:</b> {c.question}</div>
                            <div className="checks">
                              {(r?.checks ?? c.expectations.map((e) => ({ name: e, passed: false, detail: '' }))).map((k) => (
                                <span key={k.name} className={`chip ${r ? (k.passed ? 'okc' : 'hold') : ''}`} title={k.detail}>
                                  {r ? (k.passed ? '✓ ' : '✗ ') : ''}{k.name}{r && !k.passed && k.detail ? ` (${k.detail})` : ''}
                                </span>
                              ))}
                            </div>
                            {r?.error && <div className="err"><b>Error:</b> {r.error}</div>}
                            {r && <div className="answer"><b>AI answer:</b><p>{r.answer || '(no text)'}</p></div>}
                          </div>
                        </td>
                      </tr>
                    )}
                  </Fragment>
                )
              })}
            </tbody>
          </table>
        </div>
      </section>
    </main>
  )
}
