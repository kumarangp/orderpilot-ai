import { usd } from '../api/format'
import type { OrderUpdatePreview } from '../api/types'

const LABEL = { added: 'Added', changed: 'Changed', removed: 'Removed', unchanged: '' } as const

// Before -> after for a change to a saved order. Used by the AI change card (chat) and the manual Edit screen.
export function OrderChangeView({ preview }: { preview: OrderUpdatePreview }) {
  const r = preview.request
  const poChanged = (preview.purchaseOrderBefore ?? '') !== (r.customerPurchaseOrder ?? '')
  const dueChanged = (preview.requiredDateBefore ?? '') !== (r.requiredDate ?? '')
  const linesChanged = preview.changes.some((c) => c.change !== 'unchanged')
  const priceOf = (id: number) => preview.check.lines.find((l) => l.stockItemId === id)

  return (
    <div className="change-view">
      {(poChanged || dueChanged) && (
        <dl className="header-changes">
          {poChanged && (<><dt>Customer PO</dt><dd><s>{preview.purchaseOrderBefore ?? 'none'}</s> → <b>{r.customerPurchaseOrder ?? 'none'}</b></dd></>)}
          {dueChanged && (<><dt>Required by</dt><dd><s>{preview.requiredDateBefore ?? 'not set'}</s> → <b>{r.requiredDate ?? 'not set'}</b></dd></>)}
        </dl>
      )}
      <div className="scroll">
        <table className="data">
          <thead><tr><th>Item</th><th className="num">Before</th><th className="num">After</th><th className="num">Amount</th><th /></tr></thead>
          <tbody>
            {preview.changes.map((c) => {
              const line = priceOf(c.stockItemId)
              return (
                <tr key={c.stockItemId} className={`chg-${c.change}`}>
                  <td>{c.stockItemName}{line && line.backordered > 0 && <div className="warn-text">{line.backordered} will be backordered</div>}</td>
                  <td className="num">{c.quantityBefore ?? '—'}</td>
                  <td className="num"><b>{c.quantityAfter ?? '—'}</b></td>
                  <td className="num">{line ? usd(line.lineTotal) : '—'}</td>
                  <td>{c.change !== 'unchanged' && <span className={`chip chg ${c.change}`}>{LABEL[c.change]}</span>}</td>
                </tr>
              )
            })}
          </tbody>
          <tfoot>
            <tr>
              <td>Total</td>
              <td className="num">{preview.totalBefore === preview.check.total ? usd(preview.totalBefore) : <s>{usd(preview.totalBefore)}</s>}</td>
              <td className="num"><b>{usd(preview.check.total)}</b></td><td /><td />
            </tr>
          </tfoot>
        </table>
      </div>
      {linesChanged
        ? <p className="muted small">Changed lines are priced at today's prices, like a new order.</p>
        : preview.hasChanges && <p className="muted small">Only the header changes; lines and prices stay as they are.</p>}
      {linesChanged && preview.check.warnings.map((w) => <div key={w} className="warn">⚠ {w}</div>)}
      {preview.hasChanges && !preview.canSave && preview.blockReason && <div className="block">Cannot save: {preview.blockReason}</div>}
    </div>
  )
}
