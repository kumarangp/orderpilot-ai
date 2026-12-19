import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError, postJson } from '../../api/client'
import { usd } from '../../api/format'
import type { CreatedOrder, CustomerCredit, CustomerLookup, OrderCheck, OrderLineRequest, StockItemLookup } from '../../api/types'
import { Field } from '../../components/Field'
import { PageHead } from '../../components/PageHead'
import { SearchSelect, type Option } from '../../components/SearchSelect'
import { useApi } from '../../hooks/useApi'
import { SAMPLE_EMAIL } from '../sampleOrder'

// Transactions > Sales order entry: one screen. Select the customer and items, enter the details, save.
// Prices, stock and credit are checked by the SERVER (POST /api/entry/check), with the same rules the
// AI draft uses, and the save is idempotent (one key per order, so a double-click can't create two).
export default function OrderEntryPage() {
  const navigate = useNavigate()
  const [customer, setCustomer] = useState<Option | null>(null)
  const [po, setPo] = useState('')
  const [due, setDue] = useState('')
  const [item, setItem] = useState<StockItemLookup | null>(null)
  const [qty, setQty] = useState('1')
  const [lines, setLines] = useState<OrderLineRequest[]>([])
  const [check, setCheck] = useState<OrderCheck | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const [saved, setSaved] = useState<string | null>(null)
  const idempotencyKey = useRef(crypto.randomUUID())

  // ---- effort: time from the first click or keystroke, counted in the bubble phase ----
  const [startedAt, setStartedAt] = useState<number | null>(null)
  const [clicks, setClicks] = useState(0)
  const [keys, setKeys] = useState(0)
  const [now, setNow] = useState(Date.now())
  useEffect(() => {
    if (startedAt === null) return
    const t = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(t)
  }, [startedAt])
  const seconds = startedAt === null ? 0 : Math.max(0, Math.round((now - startedAt) / 1000))
  const touch = (kind: 'click' | 'key') => {
    if (startedAt === null) { setStartedAt(Date.now()); setNow(Date.now()) }
    if (kind === 'click') setClicks((c) => c + 1)
    else setKeys((k) => k + 1)
  }

  const credit = useApi<CustomerCredit>(customer ? `/entry/customers/${customer.id}/credit` : null)

  // Re-check on the server whenever the customer or the lines change.
  useEffect(() => {
    if (!customer || lines.length === 0) { setCheck(null); return }
    const controller = new AbortController()
    postJson<OrderCheck>('/entry/check', { customerId: customer.id, lines }, controller.signal)
      .then((c) => { setCheck(c); setError(null) })
      .catch((e: unknown) => { if (!controller.signal.aborted) setError(e instanceof Error ? e.message : String(e)) })
    return () => controller.abort()        // a newer change cancels the older request
  }, [customer, lines])

  const addLine = () => {
    const quantity = parseInt(qty, 10)
    if (!item || !(quantity > 0)) { setError('Pick an item and a quantity of at least 1.'); return }
    setLines((ls) => ls.some((l) => l.stockItemId === item.stockItemId)
      ? ls.map((l) => (l.stockItemId === item.stockItemId ? { ...l, quantity: l.quantity + quantity } : l))
      : [...ls, { stockItemId: item.stockItemId, quantity }])
    setItem(null); setQty('1'); setError(null)
  }
  const setLineQty = (id: number, value: string) => {
    const quantity = parseInt(value, 10)
    if (quantity > 0) setLines((ls) => ls.map((l) => (l.stockItemId === id ? { ...l, quantity } : l)))
  }

  const reset = () => {
    setCustomer(null); setPo(''); setDue(''); setItem(null); setQty('1'); setLines([]); setCheck(null); setError(null)
    setStartedAt(null); setClicks(0); setKeys(0)
    idempotencyKey.current = crypto.randomUUID()           // next order, next key
  }

  const save = async () => {
    if (!customer) return
    setSaving(true); setError(null)
    const entrySeconds = seconds, entryClicks = clicks + 1     // + this Save click
    try {
      const created = await postJson<CreatedOrder>('/entry/orders', {
        idempotencyKey: idempotencyKey.current,
        customerId: customer.id,
        customerPurchaseOrder: po.trim() || null,
        requiredDate: due || null,
        source: 'Manual',
        lines,
        entrySeconds,
        entryClicks,
      })
      setSaved(`Sales order #${created.orderId} saved for ${customer.label} · ${usd(created.check.total)} · ` +
        `entered in ${entrySeconds} s with ${entryClicks} clicks and ${keys} keystrokes.`)
      reset()
    } catch (e) {
      setError(e instanceof ApiError || e instanceof Error ? e.message : String(e))
    } finally {
      setSaving(false)
    }
  }

  const c = credit.data
  const canSave = !!customer && lines.length > 0 && !!check?.canSave && !saving

  return (
    <>
      <PageHead group="Transactions" title="Sales order entry"
        sub="Select the customer and items, enter the details, save. The same checks as the AI draft." />

      {saved && (
        <div className="flash" role="status">
          {saved} <Link to="/manual/orders">View sales orders</Link>
        </div>
      )}

      <div className="entry">
        <section className="panel form" onClick={() => touch('click')} onKeyDown={() => touch('key')}>
          <div className="form-grid">
            <SearchSelect<CustomerLookup>
              label="Customer" required placeholder="Type 2+ letters, e.g. tailspin"
              value={customer}
              onChange={(o) => { setCustomer(o); setSaved(null) }}
              path={(t) => `/customers/search?name=${encodeURIComponent(t)}`}
              toOption={(r) => ({ id: r.customerId, label: r.customerName, sub: `${r.cityName} · #${r.customerId}` })}
            />
            <Field label="Customer PO"><input className="input" placeholder="e.g. TT-4471" value={po} maxLength={50} onChange={(e) => setPo(e.target.value)} /></Field>
            <Field label="Required by"><input className="input" type="date" value={due} onChange={(e) => setDue(e.target.value)} /></Field>
          </div>

          {customer && (
            <div className="kpis four">
              <div className="kpi"><span>Credit limit</span><b>{c ? (c.creditLimit == null ? 'none' : usd(c.creditLimit)) : '…'}</b></div>
              <div className="kpi"><span>Outstanding</span><b>{c ? usd(c.outstanding) : '…'}</b></div>
              <div className="kpi"><span>Available</span><b>{c ? (c.available == null ? '—' : usd(c.available)) : '…'}</b></div>
              <div className="kpi"><span>Payment terms</span><b>{c ? `${c.paymentDays} days` : '…'}</b>{c?.isOnCreditHold && <span className="chip hold">Credit hold</span>}</div>
            </div>
          )}

          <div className="add-line">
            <SearchSelect<StockItemLookup>
              label="Item" placeholder="Type 2+ letters, e.g. rocket"
              value={item ? { id: item.stockItemId, label: item.stockItemName, sub: `${usd(item.unitPrice)} · ${item.quantityOnHand} on hand` } : null}
              onChange={(_, row) => setItem(row)}
              path={(t) => `/entry/stock-items?name=${encodeURIComponent(t)}`}
              toOption={(r) => ({ id: r.stockItemId, label: r.stockItemName, sub: `${usd(r.unitPrice)} · ${r.quantityOnHand} on hand` })}
            />
            <Field label="Quantity"><input className="input qty" type="number" min={1} value={qty} onChange={(e) => setQty(e.target.value)} /></Field>
            <button type="button" className="btn secondary" onClick={addLine} disabled={!item}>Add line</button>
          </div>

          <div className="scroll">
            <table className="data">
              <thead><tr><th>Item</th><th className="num">On hand</th><th className="num">Qty</th><th className="num">Price</th><th className="num">Amount</th><th /></tr></thead>
              <tbody>
                {check?.lines.map((l) => (
                  <tr key={l.stockItemId}>
                    <td>{l.stockItemName}{l.backordered > 0 && <div className="warn-text">{l.backordered} will be backordered</div>}</td>
                    <td className="num">{l.quantityOnHand.toLocaleString('en-US')}</td>
                    <td className="num"><input aria-label={`Quantity for ${l.stockItemName}`} className="input qty" type="number" min={1}
                      value={lines.find((x) => x.stockItemId === l.stockItemId)?.quantity ?? l.quantity}
                      onChange={(e) => setLineQty(l.stockItemId, e.target.value)} /></td>
                    <td className="num">{usd(l.unitPrice)}</td>
                    <td className="num">{usd(l.lineTotal)}</td>
                    <td className="actions"><button type="button" className="btn sm danger-outline"
                      onClick={() => setLines((ls) => ls.filter((x) => x.stockItemId !== l.stockItemId))}>Remove</button></td>
                  </tr>
                ))}
                {lines.length === 0 && <tr><td colSpan={6} className="muted">No lines yet. Pick an item and a quantity, then Add line.</td></tr>}
                {lines.length > 0 && !check && <tr><td colSpan={6} className="muted">{customer ? 'Checking prices and stock…' : `${lines.length} line(s) added. Select a customer to price them.`}</td></tr>}
              </tbody>
              {check && <tfoot><tr><td>Total</td><td /><td /><td /><td className="num">{usd(check.total)}</td><td /></tr></tfoot>}
            </table>
          </div>

          {check?.warnings.map((w) => <div key={w} className="warn">⚠ {w}</div>)}
          {check?.blockReason && <div className="block">Cannot save: {check.blockReason}</div>}
          {error && <p className="err" role="alert">{error}</p>}

          <div className="row-actions end">
            <button type="button" className="btn secondary" onClick={reset}>Clear</button>
            <button type="button" className="btn" disabled={!canSave} onClick={() => void save()}>{saving ? 'Saving…' : 'Save order'}</button>
          </div>
        </section>

        <aside className="panel effort">
          <h4>Effort so far</h4>
          <div className="kpis two">
            <div className="kpi"><b>{seconds} s</b><span>time</span></div>
            <div className="kpi"><b>{clicks}</b><span>clicks</span></div>
            <div className="kpi"><b>{keys}</b><span>keystrokes</span></div>
            <div className="kpi"><b>{lines.length}</b><span>lines</span></div>
          </div>
          <p className="muted small">Time and clicks are saved with the order, so the Manual vs AI report compares real numbers.</p>
          <details>
            <summary>Sample customer email</summary>
            <pre className="email">{SAMPLE_EMAIL}</pre>
            <button type="button" className="btn secondary"
              onClick={() => navigate('/chat', { state: { prompt: `Create an order from this email:\n\n${SAMPLE_EMAIL}` } })}>
              Do this with OrderPilot AI
            </button>
          </details>
        </aside>
      </div>
    </>
  )
}
