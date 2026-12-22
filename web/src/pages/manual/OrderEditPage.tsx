import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { postJson, putJson } from '../../api/client'
import { localDate, usd } from '../../api/format'
import type { EditableOrder, OrderLineRequest, OrderUpdatePreview, StockItemLookup, UpdatedOrder } from '../../api/types'
import { Field } from '../../components/Field'
import { OrderChangeView } from '../../components/OrderChangeView'
import { PageHead } from '../../components/PageHead'
import { SearchSelect } from '../../components/SearchSelect'
import { useApi } from '../../hooks/useApi'

// Transactions > Sales orders > Edit. Same rules and the same PUT as the AI's change card:
// change PO / required date / quantities, remove or add lines, preview before -> after, then save.
export default function OrderEditPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const order = useApi<EditableOrder>(`/entry/orders/${id}`)

  const [po, setPo] = useState('')
  const [due, setDue] = useState('')
  const [lines, setLines] = useState<OrderLineRequest[]>([])
  const [names, setNames] = useState<Record<number, string>>({})
  const [item, setItem] = useState<StockItemLookup | null>(null)
  const [qty, setQty] = useState('1')
  const [preview, setPreview] = useState<OrderUpdatePreview | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  // Load the order into the form once.
  useEffect(() => {
    const o = order.data
    if (!o) return
    setPo(o.customerPurchaseOrder ?? '')
    setDue(o.requiredDate ?? '')
    setLines(o.lines.map((l) => ({ stockItemId: l.stockItemId, quantity: l.quantity })))
    setNames(Object.fromEntries(o.lines.map((l) => [l.stockItemId, l.stockItemName])))
  }, [order.data])

  // Ask the server for before -> after whenever the form changes (it runs the real rules).
  useEffect(() => {
    if (!order.data) return
    const controller = new AbortController()
    const request = { rowVersion: order.data.rowVersion, customerPurchaseOrder: po.trim() || null, requiredDate: due || null, lines }
    const t = setTimeout(() => {
      postJson<OrderUpdatePreview>(`/entry/orders/${id}/preview-update`, request, controller.signal)
        .then((p) => { setPreview(p); setError(null) })
        .catch((e: unknown) => { if (!controller.signal.aborted) setError(e instanceof Error ? e.message : String(e)) })
    }, 250)                                       // small debounce while typing in PO
    return () => { clearTimeout(t); controller.abort() }
  }, [order.data, id, po, due, lines])

  const setLineQty = (stockItemId: number, value: string) => {
    const quantity = parseInt(value, 10)
    if (quantity > 0) setLines((ls) => ls.map((l) => (l.stockItemId === stockItemId ? { ...l, quantity } : l)))
  }
  const addLine = () => {
    const quantity = parseInt(qty, 10)
    if (!item || !(quantity > 0)) return
    setNames((n) => ({ ...n, [item.stockItemId]: item.stockItemName }))
    setLines((ls) => ls.some((l) => l.stockItemId === item.stockItemId)
      ? ls.map((l) => (l.stockItemId === item.stockItemId ? { ...l, quantity: l.quantity + quantity } : l))
      : [...ls, { stockItemId: item.stockItemId, quantity }])
    setItem(null); setQty('1')
  }

  const save = async () => {
    if (!preview) return
    setSaving(true); setError(null)
    try {
      const updated = await putJson<UpdatedOrder>(`/entry/orders/${id}`, preview.request)
      navigate('/manual/orders', { state: { flash: `Sales order #${updated.orderId} updated · new total ${usd(updated.total)}` } })
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))     // 409: someone else saved it first
      setSaving(false)
    }
  }

  if (order.error) return <p className="err">{order.error}</p>
  const o = order.data
  if (!o) return <p className="muted">Loading…</p>

  return (
    <>
      <PageHead group="Transactions" title={`Edit sales order #${o.orderId}`}
        sub={`${o.customerName} · ${o.source} order from ${localDate(o.createdAtUtc)}${o.modifiedAtUtc ? ` · last changed ${localDate(o.modifiedAtUtc)}` : ''}`} />

      <div className="edit-layout">
        <section className="panel form">
          <div className="form-grid">
            <Field label="Customer"><input className="input" value={o.customerName} disabled /></Field>
            <Field label="Customer PO"><input className="input" value={po} maxLength={50} onChange={(e) => setPo(e.target.value)} /></Field>
            <Field label="Required by"><input className="input" type="date" value={due} onChange={(e) => setDue(e.target.value)} /></Field>
          </div>

          <div className="scroll">
            <table className="data">
              <thead><tr><th>Item</th><th className="num">Qty</th><th /></tr></thead>
              <tbody>
                {lines.map((l) => (
                  <tr key={l.stockItemId}>
                    <td>{names[l.stockItemId] ?? `Item ${l.stockItemId}`}</td>
                    <td className="num"><input aria-label={`Quantity for ${names[l.stockItemId]}`} className="input qty" type="number" min={1}
                      value={l.quantity} onChange={(e) => setLineQty(l.stockItemId, e.target.value)} /></td>
                    <td className="actions"><button type="button" className="btn sm danger-outline"
                      onClick={() => setLines((ls) => ls.filter((x) => x.stockItemId !== l.stockItemId))}>Remove</button></td>
                  </tr>
                ))}
                {lines.length === 0 && <tr><td colSpan={3} className="muted">No lines. An order needs at least one.</td></tr>}
              </tbody>
            </table>
          </div>

          <div className="add-line">
            <SearchSelect<StockItemLookup>
              label="Add item" placeholder="Type 2+ letters, e.g. rocket"
              value={item ? { id: item.stockItemId, label: item.stockItemName, sub: `${usd(item.unitPrice)} · ${item.quantityOnHand} on hand` } : null}
              onChange={(_, row) => setItem(row)}
              path={(t) => `/entry/stock-items?name=${encodeURIComponent(t)}`}
              toOption={(r) => ({ id: r.stockItemId, label: r.stockItemName, sub: `${usd(r.unitPrice)} · ${r.quantityOnHand} on hand` })}
            />
            <Field label="Quantity"><input className="input qty" type="number" min={1} value={qty} onChange={(e) => setQty(e.target.value)} /></Field>
            <button type="button" className="btn secondary" onClick={addLine} disabled={!item}>Add line</button>
          </div>
        </section>

        <aside className="panel review">
          <h4>Review the change</h4>
          {preview ? <OrderChangeView preview={preview} /> : <p className="muted">Checking…</p>}
          {preview && !preview.hasChanges && <p className="muted small">No changes yet.</p>}
          {error && <p className="err" role="alert">{error}</p>}
          <div className="row-actions end">
            <Link className="btn secondary" to="/manual/orders">Cancel</Link>
            <button type="button" className="btn" disabled={!preview?.canSave || saving} onClick={() => void save()}>
              {saving ? 'Saving…' : 'Save changes'}
            </button>
          </div>
        </aside>
      </div>
    </>
  )
}
