import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { usd } from '../../api/format'
import type { CustomerListRow, MasterLookups, PagedResult } from '../../api/types'
import { DeleteDialog } from '../../components/DeleteDialog'
import { PageHead } from '../../components/PageHead'
import { Pager } from '../../components/Pager'
import { useApi } from '../../hooks/useApi'
import { useDebounce } from '../../hooks/useDebounce'

// Master > Customers: search + filter + paging on the SERVER (WideWorldImporters has 600+ customers).
export default function CustomersPage() {
  const navigate = useNavigate()
  const [text, setText] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [page, setPage] = useState(1)
  const [toDelete, setToDelete] = useState<{ id: number; name: string } | null>(null)
  const search = useDebounce(text.trim(), 300)

  const lookups = useApi<MasterLookups>('/master/lookups')
  const query = new URLSearchParams({ page: String(page) })
  if (search) query.set('search', search)
  if (categoryId) query.set('categoryId', categoryId)
  const list = useApi<PagedResult<CustomerListRow>>(`/master/customers?${query}`)

  return (
    <>
      <PageHead group="Master" title="Customers" sub="Create, find, edit and delete customer accounts."
        actions={<Link className="btn" to="/manual/customers/new">+ New customer</Link>} />

      <div className="panel">
        <div className="toolbar">
          <input className="input grow" aria-label="Search customers" placeholder="Search by name or ID…"
            value={text} onChange={(e) => { setText(e.target.value); setPage(1) }} />
          <select className="input" aria-label="Category" value={categoryId}
            onChange={(e) => { setCategoryId(e.target.value); setPage(1) }}>
            <option value="">All categories</option>
            {lookups.data?.customerCategories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </div>

        {list.error && <p className="err pad">{list.error}</p>}
        <div className="scroll">
          <table className="data">
            <thead>
              <tr><th>ID</th><th>Customer</th><th>Category</th><th>City</th><th className="num">Credit limit</th><th>Bill to</th><th /></tr>
            </thead>
            <tbody>
              {list.data?.items.map((c) => (
                <tr key={c.customerId}>
                  <td className="muted">{c.customerId}</td>
                  <td><b>{c.customerName}</b>{c.isOnCreditHold && <span className="chip hold">Credit hold</span>}</td>
                  <td>{c.category}</td>
                  <td>{c.city}</td>
                  <td className="num">{c.creditLimit == null ? 'none' : usd(c.creditLimit)}</td>
                  <td>{c.billTo}</td>
                  <td className="actions">
                    <button type="button" className="btn sm secondary" onClick={() => navigate(`/manual/customers/${c.customerId}`)}>Edit</button>
                    <button type="button" className="btn sm danger-outline" onClick={() => setToDelete({ id: c.customerId, name: c.customerName })}>Delete</button>
                  </td>
                </tr>
              ))}
              {list.data?.items.length === 0 && <tr><td colSpan={7} className="muted">No customers match.</td></tr>}
              {list.loading && !list.data && <tr><td colSpan={7} className="muted">Loading…</td></tr>}
            </tbody>
          </table>
        </div>
        {list.data && <Pager page={list.data.page} pageSize={list.data.pageSize} total={list.data.total} onPage={setPage} />}
      </div>

      <DeleteDialog target={toDelete} basePath="/master/customers" onClose={() => setToDelete(null)}
        onDeleted={(name) => {
          setToDelete(null)
          list.reload()
          navigate('.', { replace: true, state: { flash: `Customer deleted: ${name}` } })
        }} />
    </>
  )
}
