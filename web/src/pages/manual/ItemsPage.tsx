import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { num, usd } from '../../api/format'
import type { MasterLookups, PagedResult, StockItemListRow } from '../../api/types'
import { DeleteDialog } from '../../components/DeleteDialog'
import { PageHead } from '../../components/PageHead'
import { Pager } from '../../components/Pager'
import { useApi } from '../../hooks/useApi'
import { useDebounce } from '../../hooks/useDebounce'

// Master > Items: same pattern as Customers (server-side search, filter, paging, checked delete).
export default function ItemsPage() {
  const navigate = useNavigate()
  const [text, setText] = useState('')
  const [supplierId, setSupplierId] = useState('')
  const [page, setPage] = useState(1)
  const [toDelete, setToDelete] = useState<{ id: number; name: string } | null>(null)
  const search = useDebounce(text.trim(), 300)

  const lookups = useApi<MasterLookups>('/master/lookups')
  const query = new URLSearchParams({ page: String(page) })
  if (search) query.set('search', search)
  if (supplierId) query.set('supplierId', supplierId)
  const list = useApi<PagedResult<StockItemListRow>>(`/master/items?${query}`)

  return (
    <>
      <PageHead group="Master" title="Items" sub="Create, find, edit and delete stock items."
        actions={<Link className="btn" to="/manual/items/new">+ New item</Link>} />

      <div className="panel">
        <div className="toolbar">
          <input className="input grow" aria-label="Search items" placeholder="Search items by name or ID…"
            value={text} onChange={(e) => { setText(e.target.value); setPage(1) }} />
          <select className="input" aria-label="Supplier" value={supplierId}
            onChange={(e) => { setSupplierId(e.target.value); setPage(1) }}>
            <option value="">All suppliers</option>
            {lookups.data?.suppliers.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
          </select>
        </div>

        {list.error && <p className="err pad">{list.error}</p>}
        <div className="scroll">
          <table className="data">
            <thead>
              <tr><th>ID</th><th>Item</th><th>Supplier</th><th>Package</th><th className="num">Unit price</th><th className="num">On hand</th><th /></tr>
            </thead>
            <tbody>
              {list.data?.items.map((s) => (
                <tr key={s.stockItemId}>
                  <td className="muted">{s.stockItemId}</td>
                  <td><b>{s.stockItemName}</b>{s.quantityOnHand < s.reorderLevel && <span className="chip hold">Low stock</span>}</td>
                  <td>{s.supplier}</td>
                  <td>{s.unitPackage}</td>
                  <td className="num">{usd(s.unitPrice)}</td>
                  <td className="num">{num(s.quantityOnHand)}</td>
                  <td className="actions">
                    <button type="button" className="btn sm secondary" onClick={() => navigate(`/manual/items/${s.stockItemId}`)}>Edit</button>
                    <button type="button" className="btn sm danger-outline" onClick={() => setToDelete({ id: s.stockItemId, name: s.stockItemName })}>Delete</button>
                  </td>
                </tr>
              ))}
              {list.data?.items.length === 0 && <tr><td colSpan={7} className="muted">No items match.</td></tr>}
              {list.loading && !list.data && <tr><td colSpan={7} className="muted">Loading…</td></tr>}
            </tbody>
          </table>
        </div>
        {list.data && <Pager page={list.data.page} pageSize={list.data.pageSize} total={list.data.total} onPage={setPage} />}
      </div>

      <DeleteDialog target={toDelete} basePath="/master/items" onClose={() => setToDelete(null)}
        onDeleted={(name) => {
          setToDelete(null)
          list.reload()
          navigate('.', { replace: true, state: { flash: `Item deleted: ${name}` } })
        }} />
    </>
  )
}
