import { useState, type FormEvent, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import type {
  CustomerLookup, CustomerSales, LowStockItem, OrderDetails, SalesSummaryRow, ToolResult, UnshippedOrder,
} from '../api/types'
import { DataTable, day, money } from '../components/DataTable'
import { useApi } from '../hooks/useApi'

// ---------- Tool definitions: one entry per API endpoint ----------
// The same 6 tools are what the AI will call on Day 3. This page lets you try them by hand first.
interface Field {
  name: string
  label: string
  type: 'text' | 'number' | 'select'
  initial: string
  options?: string[]
  placeholder?: string
}

interface Tool {
  id: string
  label: string
  description: string
  fields: Field[]
  path: (v: Record<string, string>) => string
  render: (data: unknown) => ReactNode
}

const PERIODS = ['last-quarter', 'this-quarter', 'last-month', 'this-month', 'last-30-days', 'ytd', 'last-year', '2015', '2015-Q4', '2016-03']
const q = (v: string) => encodeURIComponent(v.trim())

function PeriodNote({ label, from, to }: { label: string; from: string; to: string }) {
  return <p className="sub">Period: <b>{label}</b> ({from} → {to})</p>
}

const TOOLS: Tool[] = [
  {
    id: 'top-customers',
    label: 'Top customers',
    description: 'Customers ranked by invoiced sales for a period.',
    fields: [
      { name: 'period', label: 'Period', type: 'select', initial: 'last-quarter', options: PERIODS },
      { name: 'top', label: 'How many', type: 'number', initial: '5' },
    ],
    path: (v) => `/orders/top-customers?period=${q(v.period)}&top=${q(v.top)}`,
    render: (d) => {
      const r = d as ToolResult<CustomerSales[]>
      const max = Math.max(...r.data.map((x) => x.totalSales), 1)
      return (
        <>
          <PeriodNote {...r.period} />
          <DataTable rows={r.data} rowKey={(x) => x.customerId} columns={[
            { key: 'customerName', label: 'Customer' },
            { key: 'totalSales', label: 'Sales', align: 'right', render: (x) => (
              <span className="barcell">{money(x.totalSales)}<i style={{ width: `${(x.totalSales / max) * 100}%` }} /></span>
            ) },
            { key: 'invoiceCount', label: 'Invoices', align: 'right' },
          ]} />
        </>
      )
    },
  },
  {
    id: 'unshipped',
    label: 'Unshipped orders',
    description: 'Orders with no invoice yet, oldest first.',
    fields: [
      { name: 'olderThanDays', label: 'Waiting at least (days)', type: 'number', initial: '0' },
      { name: 'top', label: 'How many', type: 'number', initial: '20' },
    ],
    path: (v) => `/orders/unshipped?olderThanDays=${q(v.olderThanDays)}&top=${q(v.top)}`,
    render: (d) => {
      const r = d as ToolResult<UnshippedOrder[]>
      return (
        <>
          <p className="sub">{r.period.label}</p>
          <DataTable rows={r.data} rowKey={(x) => x.orderId} empty="Every order has been invoiced." columns={[
            { key: 'orderId', label: 'Order' },
            { key: 'customerName', label: 'Customer' },
            { key: 'orderDate', label: 'Ordered', render: (x) => day(x.orderDate) },
            { key: 'daysWaiting', label: 'Days waiting', align: 'right' },
            { key: 'orderValue', label: 'Value', align: 'right', render: (x) => money(x.orderValue) },
          ]} />
        </>
      )
    },
  },
  {
    id: 'low-stock',
    label: 'Low stock',
    description: 'Stock items closest to (or below) their reorder level.',
    fields: [{ name: 'top', label: 'How many', type: 'number', initial: '10' }],
    path: (v) => `/stock/low?top=${q(v.top)}`,
    render: (d) => (
      <DataTable rows={d as LowStockItem[]} rowKey={(x) => x.stockItemId} columns={[
        { key: 'stockItemName', label: 'Item' },
        { key: 'quantityOnHand', label: 'On hand', align: 'right' },
        { key: 'reorderLevel', label: 'Reorder at', align: 'right' },
        { key: 'belowReorderLevel', label: 'Status', render: (x) => (
          <span className={`pill ${x.belowReorderLevel ? 'failed' : 'ok'}`}>{x.belowReorderLevel ? 'Reorder now' : 'OK'}</span>
        ) },
      ]} />
    ),
  },
  {
    id: 'sales-summary',
    label: 'Sales by month',
    description: 'Invoiced sales per month for a period.',
    fields: [{ name: 'period', label: 'Period', type: 'select', initial: 'last-year', options: PERIODS }],
    path: (v) => `/orders/sales-summary?period=${q(v.period)}`,
    render: (d) => {
      const r = d as ToolResult<SalesSummaryRow[]>
      const max = Math.max(...r.data.map((x) => x.totalSales), 1)
      return (
        <>
          <PeriodNote {...r.period} />
          <div className="bars">
            {r.data.map((x) => (
              <div key={`${x.year}-${x.month}`} className="barrow">
                <span>{x.year}-{String(x.month).padStart(2, '0')}</span>
                <i style={{ width: `${(x.totalSales / max) * 100}%` }} />
                <b>{money(x.totalSales)}</b>
              </div>
            ))}
          </div>
        </>
      )
    },
  },
  {
    id: 'order',
    label: 'Order details',
    description: 'One order with its lines. Try 73595 or 73420.',
    fields: [{ name: 'orderId', label: 'Order number', type: 'number', initial: '73595' }],
    path: (v) => `/orders/${q(v.orderId)}`,
    render: (d) => {
      const o = d as OrderDetails
      return (
        <>
          <p className="sub">
            <b>#{o.header.orderId}</b> · {o.header.customerName} · ordered {day(o.header.orderDate)} ·{' '}
            {o.header.isInvoiced ? 'invoiced' : 'not invoiced yet'} · total <b>{money(o.orderTotal)}</b>
          </p>
          <DataTable rows={o.lines} rowKey={(x) => `${x.stockItemId}-${x.description}`} columns={[
            { key: 'description', label: 'Item' },
            { key: 'quantity', label: 'Qty', align: 'right' },
            { key: 'unitPrice', label: 'Price', align: 'right', render: (x) => money(x.unitPrice) },
            { key: 'lineTotal', label: 'Amount', align: 'right', render: (x) => money(x.lineTotal) },
          ]} />
        </>
      )
    },
  },
  {
    id: 'customers',
    label: 'Find customer',
    description: 'Search by part of the name (results cached for 10 minutes).',
    fields: [{ name: 'name', label: 'Name contains', type: 'text', initial: 'Tailspin', placeholder: 'e.g. tailspin' }],
    path: (v) => `/customers/search?name=${q(v.name)}`,
    render: (d) => (
      <DataTable rows={d as CustomerLookup[]} rowKey={(x) => x.customerId} empty="No customers match." columns={[
        { key: 'customerName', label: 'Customer' },
        { key: 'cityName', label: 'City' },
        { key: 'phoneNumber', label: 'Phone' },
        { key: 'creditLimit', label: 'Credit limit', align: 'right', render: (x) => (x.creditLimit == null ? '—' : money(x.creditLimit)) },
      ]} />
    ),
  },
]

const initialValues = (t: Tool) => Object.fromEntries(t.fields.map((f) => [f.name, f.initial]))

export default function ExplorerPage() {
  // The selected tool lives in the URL (?tool=low-stock), so it survives refresh and can be bookmarked.
  const [params, setParams] = useSearchParams()
  const tool = TOOLS.find((t) => t.id === params.get('tool')) ?? TOOLS[0]

  return (
    <main>
      <h1>Data explorer</h1>
      <p className="sub">The six read-only order tools. On Day 3 the AI calls these same endpoints.</p>

      <div className="tabs" role="tablist">
        {TOOLS.map((t) => (
          <button key={t.id} type="button" role="tab" aria-selected={t.id === tool.id}
            className={t.id === tool.id ? 'on' : ''} onClick={() => setParams({ tool: t.id })}>
            {t.label}
          </button>
        ))}
      </div>

      {/* key={tool.id} resets the panel's state when switching tools */}
      <ToolPanel key={tool.id} tool={tool} />
    </main>
  )
}

function ToolPanel({ tool }: { tool: Tool }) {
  const [values, setValues] = useState<Record<string, string>>(() => initialValues(tool))
  const [path, setPath] = useState<string | null>(() => tool.path(initialValues(tool)))   // run once on open
  const result = useApi<unknown>(path)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    const next = tool.path(values)
    if (next === path) result.reload()
    else setPath(next)
  }

  return (
    <section className="card">
      <p className="sub" style={{ marginTop: 0 }}>{tool.description}</p>
      <form className="toolform" onSubmit={submit}>
        {tool.fields.map((f) => (
          <label key={f.name}>
            <span>{f.label}</span>
            {f.type === 'select' ? (
              <select id={`f-${f.name}`} value={values[f.name]} onChange={(e) => setValues({ ...values, [f.name]: e.target.value })}>
                {f.options!.map((o) => <option key={o}>{o}</option>)}
              </select>
            ) : (
              <input id={`f-${f.name}`} type={f.type} value={values[f.name]} placeholder={f.placeholder}
                onChange={(e) => setValues({ ...values, [f.name]: e.target.value })} />
            )}
          </label>
        ))}
        <button type="submit" disabled={result.loading}>{result.loading ? 'Running…' : 'Run'}</button>
      </form>

      {path && (
        <p className="reqline">
          <code>GET /api{path}</code>
          {result.ms !== null && !result.loading && <span> · {result.ms} ms</span>}
        </p>
      )}

      {result.error ? <p className="error">{result.error}</p> : result.data !== null && !result.loading && tool.render(result.data)}
    </section>
  )
}
