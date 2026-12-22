import { useRef, useState } from 'react'
import { postJson } from '../api/client'
import type { CreatedOrder, OrderCheck, OrderDraft } from '../api/types'

// Order amounts show cents (the shared money() helper rounds to whole dollars for charts).
const money = (n: number) => n.toLocaleString('en-US', { style: 'currency', currency: 'USD' })

// Shared by the AI draft (chat) and the manual wizard's review step: same table, same warnings.
export function OrderCheckView({ check }: { check: OrderCheck }) {
  return (
    <>
      <div className="scroll">
        <table className="grid-table">
          <thead>
            <tr><th>Item</th><th className="num">Qty</th><th className="num">Price</th><th className="num">Amount</th><th>Stock</th></tr>
          </thead>
          <tbody>
            {check.lines.map((l) => (
              <tr key={l.stockItemId}>
                <td>{l.stockItemName}</td>
                <td className="num">{l.quantity}</td>
                <td className="num">{money(l.unitPrice)}</td>
                <td className="num">{money(l.lineTotal)}</td>
                <td>{l.backordered > 0 ? <span className="warn-text">{l.quantityOnHand} in stock, {l.backordered} backorder</span> : 'OK'}</td>
              </tr>
            ))}
            <tr><td><b>Total</b></td><td /><td /><td className="num"><b>{money(check.total)}</b></td><td /></tr>
          </tbody>
        </table>
      </div>
      <p className="sub" style={{ margin: '8px 0 0' }}>
        Credit: {check.customer.creditLimit == null
          ? 'no limit (billed to head office)'
          : `${money(check.customer.available ?? 0)} available of ${money(check.customer.creditLimit)}`}
      </p>
      {check.warnings.map((w) => <p key={w} className="warn-text">⚠ {w}</p>)}
      {check.blockReason && <p className="error">✖ {check.blockReason}</p>}
    </>
  )
}

// HUMAN IN THE LOOP: the AI only proposes. Nothing is saved until the user presses Confirm,
// which calls the same validated API as the manual screen.
export function DraftOrderCard({ draft, startedAt, onOutcome }: {
  draft: OrderDraft
  startedAt: number
  onOutcome?: (note: string) => void       // Day 8: tells the chat history what happened to this draft
}) {
  // One idempotency key per draft: pressing Confirm twice (or a retry) can never create two orders.
  const key = useRef(crypto.randomUUID())
  const [state, setState] = useState<'draft' | 'saving' | 'saved' | 'discarded' | 'error'>('draft')
  const [result, setResult] = useState<CreatedOrder | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [savedAfter, setSavedAfter] = useState<number | null>(null)

  const confirm = async () => {
    setState('saving')
    try {
      const created = await postJson<CreatedOrder>('/entry/orders', {
        idempotencyKey: key.current,
        customerId: draft.customerId,
        customerPurchaseOrder: draft.customerPurchaseOrder,
        requiredDate: draft.requiredDate || null,
        source: 'AI',
        lines: draft.lines,
        // Day 6: effort for the Manual vs AI report: question to confirm, 2 clicks (Send + Confirm)
        entrySeconds: Math.round((Date.now() - startedAt) / 1000),
        entryClicks: 2,
      })
      setResult(created)
      onOutcome?.(`The user confirmed this draft and it was saved as sales order #${created.orderId}. ` +
        `To change it, use draft_order_change with orderId ${created.orderId}; do not draft it again.`)
      setSavedAfter(Math.round((Date.now() - startedAt) / 1000))
      setState('saved')
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))
      setState('error')
    }
  }

  return (
    <div className={`draft ${state}`}>
      <div className="draft-head">
        <b>Draft order · {draft.check.customer.customerName}</b>
        <span className="sub">
          {draft.customerPurchaseOrder ? `PO ${draft.customerPurchaseOrder}` : 'no PO'}
          {draft.requiredDate ? ` · required by ${draft.requiredDate}` : ''}
        </span>
      </div>
      <OrderCheckView check={draft.check} />

      {state === 'saved' && result && (
        <p className="saved-msg">
          ✔ Sales order <b>#{result.orderId}</b> {result.alreadyExisted ? 'already existed (same key, no duplicate created)' : 'created'}
          {savedAfter !== null && ` · ${savedAfter} s from question to saved order, 1 click`}
        </p>
      )}
      {state === 'discarded' && <p className="sub">Draft discarded. Nothing was saved.</p>}
      {state === 'error' && <p className="error">{error}</p>}

      {(state === 'draft' || state === 'saving' || state === 'error') && (
        <div className="row-btns">
          <button type="button" onClick={() => void confirm()} disabled={!draft.check.canSave || state === 'saving'}>
            {state === 'saving' ? 'Saving…' : 'Confirm order'}
          </button>
          <button type="button" className="ghost" onClick={() => { setState('discarded'); onOutcome?.('The user discarded this draft. Nothing was saved.') }}>Discard</button>
        </div>
      )}
    </div>
  )
}
