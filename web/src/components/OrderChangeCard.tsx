import { useState } from 'react'
import { putJson } from '../api/client'
import { usd } from '../api/format'
import type { OrderUpdatePreview, UpdatedOrder } from '../api/types'
import { OrderChangeView } from './OrderChangeView'

// Day 8, HUMAN IN THE LOOP for changes: the AI proposes a change to a saved order; nothing is saved
// until the user presses Confirm, which calls the same PUT as the manual Edit screen.
// The request carries the order's RowVersion, so if someone changed the order meanwhile the
// server answers 409 and nothing is overwritten.
export function OrderChangeCard({ change, onOutcome }: { change: OrderUpdatePreview; onOutcome?: (note: string) => void }) {
  const [state, setState] = useState<'draft' | 'saving' | 'saved' | 'discarded' | 'error'>('draft')
  const [result, setResult] = useState<UpdatedOrder | null>(null)
  const [error, setError] = useState<string | null>(null)

  const confirm = async () => {
    setState('saving')
    try {
      const updated = await putJson<UpdatedOrder>(`/entry/orders/${change.orderId}`, change.request)
      setResult(updated)
      setState('saved')
      onOutcome?.(`The user confirmed this change: sales order #${updated.orderId} was updated.`)
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))
      setState('error')
    }
  }

  return (
    <div className={`draft ${state}`}>
      <div className="draft-head">
        <b>Change to order #{change.orderId} · {change.customerName}</b>
        <span className="sub">nothing is saved until you confirm</span>
      </div>
      <OrderChangeView preview={change} />

      {state === 'saved' && result && (
        <p className="saved-msg">✔ Order <b>#{result.orderId}</b> updated · new total {usd(result.total)}</p>
      )}
      {state === 'discarded' && <p className="sub">Change discarded. The order was not touched.</p>}
      {state === 'error' && <p className="error">{error}</p>}

      {(state === 'draft' || state === 'saving') && (
        <div className="row-btns">
          <button type="button" onClick={() => void confirm()} disabled={!change.canSave || state === 'saving'}>
            {state === 'saving' ? 'Saving…' : 'Confirm change'}
          </button>
          <button type="button" className="ghost"
            onClick={() => { setState('discarded'); onOutcome?.('The user discarded this change. The order was not changed.') }}>
            Discard
          </button>
        </div>
      )}
    </div>
  )
}
