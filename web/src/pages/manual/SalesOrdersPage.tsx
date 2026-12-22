import { Fragment, useState } from 'react'
import { Link } from 'react-router'
import { localDate, usd } from '../../api/format'
import type { OrderRegister } from '../../api/types'
import { PageHead } from '../../components/PageHead'
import { useApi } from '../../hooks/useApi'

// Transactions > Sales orders: every order saved by OrderPilot, manual or AI-confirmed, newest first.
export default function SalesOrdersPage() {
  const [source, setSource] = useState('')
  const [open, setOpen] = useState<number | null>(null)
  const data = useApi<OrderRegister>(`/reports/orders${source ? `?source=${source}` : ''}`)

  return (
    <>
      <PageHead group="Transactions" title="Sales orders" sub="Every saved order, manual or AI-confirmed."
        actions={<Link className="btn" to="/manual/order-entry">+ New order</Link>} />
      <div className="panel">
        <div className="toolbar">
          <label className="inline">Source
            <select className="input" value={source} onChange={(e) => setSource(e.target.value)}>
              <option value="">All</option><option value="Manual">Manual</option><option value="AI">AI</option>
            </select>
          </label>
        </div>
        {data.error && <p className="err pad">{data.error}</p>}
        <div className="scroll">
          <table className="data">
            <thead><tr><th>Order no.</th><th>Date</th><th>Customer</th><th>PO</th><th>Source</th><th className="num">Total</th><th>Entered in</th><th /></tr></thead>
            <tbody>
              {data.data?.orders.map((o) => (
                <Fragment key={o.orderId}>
                  <tr>
                    <td><b>#{o.orderId}</b>{o.modifiedAtUtc && <span className="chip edited" title={`Changed ${localDate(o.modifiedAtUtc)}`}>edited</span>}</td>
                    <td>{localDate(o.createdAtUtc)}</td>
                    <td>{o.customerName}</td>
                    <td>{o.customerPurchaseOrder ?? '—'}</td>
                    <td><span className={`chip ${o.source === 'AI' ? 'ai' : 'manual'}`}>{o.source}</span></td>
                    <td className="num">{usd(o.total)}</td>
                    <td className="muted">{o.entrySeconds == null ? '—' : `${o.entrySeconds} s · ${o.entryClicks} clicks`}</td>
                    <td className="actions"><Link className="btn sm secondary" to={`/manual/orders/${o.orderId}/edit`}>Edit</Link> <button type="button" className="btn sm secondary" aria-expanded={open === o.orderId}
                      onClick={() => setOpen(open === o.orderId ? null : o.orderId)}>{open === o.orderId ? 'Hide lines' : 'View lines'}</button></td>
                  </tr>
                  {open === o.orderId && (
                    <tr className="detail">
                      <td colSpan={8}>
                        {o.lines.map((l) => (
                          <div key={l.stockItemId}>{l.quantity} × {l.stockItemName} @ {usd(l.unitPrice)} = <b>{usd(l.lineTotal)}</b></div>
                        ))}
                        <div className="muted">Required by {o.requiredDate ?? 'not set'}</div>
                      </td>
                    </tr>
                  )}
                </Fragment>
              ))}
              {data.data?.orders.length === 0 && <tr><td colSpan={8} className="muted">No orders yet.</td></tr>}
              {data.loading && !data.data && <tr><td colSpan={8} className="muted">Loading…</td></tr>}
            </tbody>
          </table>
        </div>
      </div>
    </>
  )
}
