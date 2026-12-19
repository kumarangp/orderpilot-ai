import { useState } from 'react'
import { localDate, num, usd } from '../../api/format'
import type { CustomerSalesTotal, EntryEffort, OrderRegister, ReorderRow } from '../../api/types'
import { PageHead } from '../../components/PageHead'
import { useApi } from '../../hooks/useApi'

// Reports: read-only screens over /api/reports/*. Small and similar, so they live in one file.

function DateRange({ from, to, setFrom, setTo }: { from: string; to: string; setFrom: (v: string) => void; setTo: (v: string) => void }) {
  return (
    <>
      <label className="inline">From<input className="input" type="date" value={from} onChange={(e) => setFrom(e.target.value)} /></label>
      <label className="inline">To<input className="input" type="date" value={to} onChange={(e) => setTo(e.target.value)} /></label>
    </>
  )
}

const qs = (params: Record<string, string>) => {
  const q = new URLSearchParams(Object.entries(params).filter(([, v]) => v !== '')).toString()
  return q ? `?${q}` : ''
}

// ---------- Order register ----------
export function OrderRegisterPage() {
  const [source, setSource] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const data = useApi<OrderRegister>(`/reports/orders${qs({ source, from, to })}`)

  return (
    <>
      <PageHead group="Reports" title="Order register" sub="All orders for the period with totals." />
      <div className="panel">
        <div className="toolbar">
          <label className="inline">Source
            <select className="input" value={source} onChange={(e) => setSource(e.target.value)}>
              <option value="">All</option><option value="Manual">Manual</option><option value="AI">AI</option>
            </select>
          </label>
          <DateRange from={from} to={to} setFrom={setFrom} setTo={setTo} />
        </div>
        {data.error && <p className="err pad">{data.error}</p>}
        <div className="scroll">
          <table className="data">
            <thead><tr><th>Order no.</th><th>Date</th><th>Customer</th><th>Source</th><th className="num">Lines</th><th className="num">Total</th></tr></thead>
            <tbody>
              {data.data?.orders.map((o) => (
                <tr key={o.orderId}>
                  <td><b>#{o.orderId}</b></td><td>{localDate(o.createdAtUtc)}</td><td>{o.customerName}</td>
                  <td><span className={`chip ${o.source === 'AI' ? 'ai' : 'manual'}`}>{o.source}</span></td>
                  <td className="num">{o.lines.length}</td><td className="num">{usd(o.total)}</td>
                </tr>
              ))}
              {data.data?.orders.length === 0 && <tr><td colSpan={6} className="muted">No orders in this period.</td></tr>}
            </tbody>
            {data.data && (
              <tfoot><tr><td>{data.data.count} orders</td><td /><td /><td /><td /><td className="num">{usd(data.data.total)}</td></tr></tfoot>
            )}
          </table>
        </div>
      </div>
    </>
  )
}

// ---------- Sales by customer ----------
export function SalesByCustomerPage() {
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const data = useApi<CustomerSalesTotal[]>(`/reports/sales-by-customer${qs({ from, to })}`)
  const max = Math.max(1, ...(data.data ?? []).map((r) => r.total))

  return (
    <>
      <PageHead group="Reports" title="Sales by customer" sub="Order value per customer, highest first." />
      <div className="panel">
        <div className="toolbar"><DateRange from={from} to={to} setFrom={setFrom} setTo={setTo} /></div>
        {data.error && <p className="err pad">{data.error}</p>}
        <div className="hbars">
          {data.data?.map((r) => (
            <div key={r.customerId} className="hbar">
              <span>{r.customerName} <small className="muted">· {r.orders} order{r.orders === 1 ? '' : 's'}</small></span>
              <div className="track"><div className="fill" style={{ width: `${Math.max(2, (r.total / max) * 100)}%` }} /></div>
              <b>{usd(r.total)}</b>
            </div>
          ))}
          {data.data?.length === 0 && <p className="muted">No orders in this period.</p>}
        </div>
      </div>
    </>
  )
}

// ---------- Manual vs AI ----------
export function ManualVsAiPage() {
  const data = useApi<EntryEffort[]>('/reports/manual-vs-ai')
  const manual = data.data?.find((r) => r.source === 'Manual')
  const ai = data.data?.find((r) => r.source === 'AI')
  const fmt = (v: number | null | undefined, unit = '') => (v == null ? '—' : `${v}${unit}`)
  const speedup = manual?.averageSeconds && ai?.averageSeconds ? Math.round(manual.averageSeconds / ai.averageSeconds) : null

  return (
    <>
      <PageHead group="Reports" title="Manual vs AI" sub="Effort per order, by how it was entered." />
      {data.error && <p className="err">{data.error}</p>}
      <div className="kpis three">
        {[
          { label: 'Average time per order', m: fmt(manual?.averageSeconds, ' s'), a: fmt(ai?.averageSeconds, ' s') },
          { label: 'Average clicks per order', m: fmt(manual?.averageClicks), a: fmt(ai?.averageClicks) },
          { label: 'Orders entered', m: fmt(manual?.orders), a: fmt(ai?.orders) },
        ].map((k) => (
          <div key={k.label} className="panel kpi-pair">
            <span>{k.label}</span>
            <div><b>{k.m}</b><small>Manual</small></div>
            <div><b className="acc">{k.a}</b><small>AI + confirm</small></div>
          </div>
        ))}
      </div>
      <div className="panel">
        {speedup
          ? <p>On these orders the AI draft plus a person pressing Confirm took <b>{ai!.averageSeconds} s</b> against <b>{manual!.averageSeconds} s</b> by
              hand, about <b>{speedup}× faster</b>, with {ai!.averageClicks} clicks instead of {manual!.averageClicks}. Both paths run the same price,
              stock and credit checks, and every AI order still needed a person to confirm it.</p>
          : <p className="muted">Enter at least one order by hand and confirm one AI draft to compare them.</p>}
        <p className="muted small">Averages use orders saved from Day 6 on; older orders have no time or clicks recorded
          ({(manual?.orders ?? 0) - (manual?.ordersWithEffort ?? 0) + (ai?.orders ?? 0) - (ai?.ordersWithEffort ?? 0)} such orders).</p>
      </div>
    </>
  )
}

// ---------- Stock reorder ----------
export function StockReorderPage() {
  const data = useApi<ReorderRow[]>('/reports/stock-reorder')

  return (
    <>
      <PageHead group="Reports" title="Stock reorder" sub="Items below their reorder level, with a suggested order in whole outer packs."
        actions={<button type="button" className="btn secondary" onClick={data.reload}>Refresh</button>} />
      <div className="panel">
        {data.error && <p className="err pad">{data.error}</p>}
        <div className="scroll">
          <table className="data">
            <thead><tr><th>Item</th><th>Supplier</th><th className="num">On hand</th><th className="num">Reorder level</th><th className="num">Target</th><th className="num">Per outer</th><th className="num">Suggested qty</th></tr></thead>
            <tbody>
              {data.data?.map((r) => (
                <tr key={r.stockItemId}>
                  <td><b>{r.stockItemName}</b></td><td>{r.supplier}</td>
                  <td className="num low">{num(r.quantityOnHand)}</td><td className="num">{num(r.reorderLevel)}</td>
                  <td className="num">{num(r.targetStockLevel)}</td><td className="num">{num(r.quantityPerOuter)}</td>
                  <td className="num"><b>{num(r.suggestedQuantity)}</b></td>
                </tr>
              ))}
              {data.data?.length === 0 && <tr><td colSpan={7} className="muted">Every item is at or above its reorder level.</td></tr>}
              {data.loading && !data.data && <tr><td colSpan={7} className="muted">Loading…</td></tr>}
            </tbody>
          </table>
        </div>
      </div>
    </>
  )
}
