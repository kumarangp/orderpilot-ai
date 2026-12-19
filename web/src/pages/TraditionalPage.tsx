import { useEffect, useReducer, useRef, useState, type ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { postJson } from '../api/client'
import type { CreatedOrder, CustomerCredit, CustomerLookup, OrderCheck, StockItemLookup } from '../api/types'
import { OrderCheckView } from '../components/DraftOrderCard'
import { money } from '../components/DataTable'
import { useApi } from '../hooks/useApi'
import { useDebounce } from '../hooks/useDebounce'
import { SAMPLE_EMAIL } from './sampleOrder'

// ---------- Wizard state: one reducer, named actions (useReducer) ----------
interface Line { item: StockItemLookup; quantity: number }
interface State {
  step: 0 | 1 | 2 | 3
  customer: CustomerLookup | null
  creditChecked: boolean
  lines: Line[]
  po: string
  due: string
  screens: number
}
type Action =
  | { type: 'SELECT_CUSTOMER'; customer: CustomerLookup }
  | { type: 'SET_CREDIT_CHECKED'; value: boolean }
  | { type: 'ADD_LINE'; item: StockItemLookup }
  | { type: 'SET_QTY'; id: number; quantity: number }
  | { type: 'REMOVE_LINE'; id: number }
  | { type: 'SET_FIELD'; field: 'po' | 'due'; value: string }
  | { type: 'GO'; step: State['step'] }
  | { type: 'RESET' }

const initial: State = { step: 0, customer: null, creditChecked: false, lines: [], po: '', due: '', screens: 1 }

function reducer(s: State, a: Action): State {
  switch (a.type) {
    case 'SELECT_CUSTOMER': return { ...s, customer: a.customer, creditChecked: false, step: 1, screens: s.screens + 1 }
    case 'SET_CREDIT_CHECKED': return { ...s, creditChecked: a.value }
    case 'ADD_LINE':
      return s.lines.some((l) => l.item.stockItemId === a.item.stockItemId) ? s : { ...s, lines: [...s.lines, { item: a.item, quantity: 1 }] }
    case 'SET_QTY': return { ...s, lines: s.lines.map((l) => (l.item.stockItemId === a.id ? { ...l, quantity: a.quantity } : l)) }
    case 'REMOVE_LINE': return { ...s, lines: s.lines.filter((l) => l.item.stockItemId !== a.id) }
    case 'SET_FIELD': return { ...s, [a.field]: a.value }
    case 'GO': return { ...s, step: a.step, screens: s.screens + 1 }
    case 'RESET': return initial
  }
}

const STEPS = ['1. Customer', '2. Credit check', '3. Order lines', '4. Review & save']

export default function TraditionalPage() {
  const [s, dispatch] = useReducer(reducer, initial)
  const navigate = useNavigate()

  // ---- effort metrics: time, clicks, keystrokes ----
  const [startedAt, setStartedAt] = useState<number | null>(null)
  const [stoppedAt, setStoppedAt] = useState<number | null>(null)
  const [now, setNow] = useState(Date.now())
  const [clicks, setClicks] = useState(0)
  const [keys, setKeys] = useState(0)
  const running = startedAt !== null && stoppedAt === null
  useEffect(() => {
    if (!running) return
    const id = setInterval(() => setNow(Date.now()), 500)
    return () => clearInterval(id)
  }, [running])
  const seconds = startedAt ? Math.round(((stoppedAt ?? now) - startedAt) / 1000) : 0
  const touch = (kind: 'click' | 'key') => {
    if (stoppedAt !== null) return
    if (startedAt === null) setStartedAt(Date.now())
    if (kind === 'click') setClicks((c) => c + 1)
    else setKeys((k) => k + 1)
  }

  // One idempotency key per order attempt: a double-click on Save can't create two orders.
  const idempotencyKey = useRef(crypto.randomUUID())
  const [saved, setSaved] = useState<CreatedOrder | null>(null)

  const restart = () => {
    dispatch({ type: 'RESET' })
    idempotencyKey.current = crypto.randomUUID()
    setSaved(null); setStartedAt(null); setStoppedAt(null); setClicks(0); setKeys(0)
  }

  return (
    <main>
      <h1>Traditional way</h1>
      <p className="sub">Enter the order from the email by hand. Your time, clicks and keystrokes are counted, then compare with the AI.</p>

      <div className="metrics">
        <Metric label="time" value={`${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`} />
        <Metric label="clicks" value={clicks} />
        <Metric label="keystrokes" value={keys} />
        <Metric label="screens" value={s.screens} />
      </div>

      <div className="manual">
        <aside className="card email">
          <pre>{SAMPLE_EMAIL}</pre>
          <button type="button" className="ghost" onClick={() => navigate('/chat', { state: { prompt: `Create an order from this email:\n\n${SAMPLE_EMAIL}` } })}>
            Do this with OrderPilot AI
          </button>
        </aside>

        {/* Count in the BUBBLE phase (onClick, not onClickCapture). A state update in the capture phase
            re-renders before the checkbox's onChange runs, so React resets the box and the tick is lost. */}
        <section onClick={() => touch('click')} onKeyDown={() => touch('key')}>
          <div className="steps">
            {STEPS.map((n, i) => <span key={n} className={i === s.step ? 'on' : i < s.step ? 'done' : ''}>{n}</span>)}
          </div>
          <div className="card">
            {s.step === 0 && <CustomerStep onPick={(c) => dispatch({ type: 'SELECT_CUSTOMER', customer: c })} />}
            {s.step === 1 && s.customer && <CreditStep customer={s.customer} checked={s.creditChecked} dispatch={dispatch} />}
            {s.step === 2 && <LinesStep s={s} dispatch={dispatch} />}
            {s.step === 3 && s.customer && (
              <ReviewStep s={s} dispatch={dispatch} idempotencyKey={idempotencyKey.current} saved={saved}
                onSaved={(o) => { setSaved(o); setStoppedAt(Date.now()) }} />
            )}
          </div>

          {saved && (
            <div className="result">
              ✔ Sales order <b>#{saved.orderId}</b> saved. By hand it took <b>{seconds} s</b>, <b>{clicks}</b> clicks,{' '}
              <b>{keys}</b> keystrokes and <b>{s.screens}</b> screens.
              <div className="row-btns">
                <button type="button" onClick={() => navigate('/chat', { state: { prompt: `Create an order from this email:\n\n${SAMPLE_EMAIL}` } })}>
                  Now do it with AI
                </button>
                <button type="button" className="ghost" onClick={restart}>Start over</button>
              </div>
            </div>
          )}
        </section>
      </div>
    </main>
  )
}

function Metric({ label, value }: { label: string; value: ReactNode }) {
  return <div><b>{value}</b><span>{label}</span></div>
}

// ---------- Step 1: find the customer (debounced search) ----------
function CustomerStep({ onPick }: { onPick: (c: CustomerLookup) => void }) {
  const [text, setText] = useState('')
  const term = useDebounce(text.trim(), 300)
  const results = useApi<CustomerLookup[]>(term.length >= 3 ? `/customers/search?name=${encodeURIComponent(term)}` : null)
  return (
    <>
      <h3>Find the customer</h3>
      <input id="cust-search" className="wide" placeholder="Type at least 3 letters, e.g. tailspin" value={text} onChange={(e) => setText(e.target.value)} />
      <div className="pick">
        {term.length < 3 && <p className="sub">Results appear here</p>}
        {results.loading && term.length >= 3 && <p className="sub">Searching…</p>}
        {results.data?.map((c) => (
          <button key={c.customerId} type="button" onClick={() => onPick(c)}>
            <span>{c.customerName}</span><small>{c.cityName} · #{c.customerId}</small>
          </button>
        ))}
      </div>
    </>
  )
}

// ---------- Step 2: credit check ----------
function CreditStep({ customer, checked, dispatch }: { customer: CustomerLookup; checked: boolean; dispatch: (a: Action) => void }) {
  const credit = useApi<CustomerCredit>(`/entry/customers/${customer.customerId}/credit`)
  return (
    <>
      <h3>Check credit for {customer.customerName}</h3>
      {credit.error && <p className="error">{credit.error}</p>}
      {credit.data && (
        <div className="grid3">
          <div><span>Credit limit</span><b>{credit.data.creditLimit == null ? 'none' : money(credit.data.creditLimit)}</b></div>
          <div><span>Outstanding</span><b>{money(credit.data.outstanding)}</b></div>
          <div><span>Available</span><b>{credit.data.available == null ? '—' : money(credit.data.available)}</b></div>
        </div>
      )}
      <p>Open <b>Customer Credit Terms.pdf</b> and confirm this customer may order on account.</p>
      <label className="chk">
        <input type="checkbox" checked={checked} onChange={(e) => dispatch({ type: 'SET_CREDIT_CHECKED', value: e.target.checked })} />
        I read the credit terms and the customer is in good standing
      </label>
      <div className="row-btns">
        <button type="button" className="ghost" onClick={() => dispatch({ type: 'GO', step: 0 })}>Back</button>
        <button type="button" disabled={!checked} onClick={() => dispatch({ type: 'GO', step: 2 })}>Next</button>
      </div>
    </>
  )
}

// ---------- Step 3: order lines ----------
function LinesStep({ s, dispatch }: { s: State; dispatch: (a: Action) => void }) {
  const [text, setText] = useState('')
  const term = useDebounce(text.trim(), 300)
  const results = useApi<StockItemLookup[]>(term.length >= 2 ? `/entry/stock-items?name=${encodeURIComponent(term)}` : null)
  return (
    <>
      <h3>Add order lines</h3>
      <input id="item-search" className="wide" placeholder="Search stock item, e.g. rocket, carton, sedan" value={text} onChange={(e) => setText(e.target.value)} />
      <div className="pick">
        {results.data?.map((i) => (
          <button key={i.stockItemId} type="button" onClick={() => dispatch({ type: 'ADD_LINE', item: i })}>
            <span>{i.stockItemName}</span><small>{money(i.unitPrice)} · {i.quantityOnHand} on hand</small>
          </button>
        ))}
      </div>
      <div className="scroll">
        <table className="grid-table">
          <thead><tr><th>Item</th><th className="num">On hand</th><th className="num">Qty</th><th className="num">Amount</th><th /></tr></thead>
          <tbody>
            {s.lines.length === 0 && <tr><td colSpan={5} className="sub">No lines yet</td></tr>}
            {s.lines.map((l) => (
              <tr key={l.item.stockItemId}>
                <td>{l.item.stockItemName}{l.quantity > l.item.quantityOnHand && <div className="warn-text">Only {l.item.quantityOnHand} in stock</div>}</td>
                <td className="num">{l.item.quantityOnHand}</td>
                <td className="num">
                  <input aria-label="Quantity" type="number" min={1} className="qty" value={l.quantity}
                    onChange={(e) => dispatch({ type: 'SET_QTY', id: l.item.stockItemId, quantity: Math.max(1, Number(e.target.value) || 1) })} />
                </td>
                <td className="num">{money(l.quantity * l.item.unitPrice)}</td>
                <td><button type="button" className="ghost small" onClick={() => dispatch({ type: 'REMOVE_LINE', id: l.item.stockItemId })}>Remove</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="grid2">
        <label>Customer PO<input id="po" value={s.po} onChange={(e) => dispatch({ type: 'SET_FIELD', field: 'po', value: e.target.value })} /></label>
        <label>Required by<input id="due" type="date" value={s.due} onChange={(e) => dispatch({ type: 'SET_FIELD', field: 'due', value: e.target.value })} /></label>
      </div>
      <div className="row-btns">
        <button type="button" className="ghost" onClick={() => dispatch({ type: 'GO', step: 1 })}>Back</button>
        <button type="button" disabled={s.lines.length === 0} onClick={() => dispatch({ type: 'GO', step: 3 })}>Review</button>
      </div>
    </>
  )
}

// ---------- Step 4: server-side check, then save (idempotent) ----------
function ReviewStep({ s, dispatch, idempotencyKey, saved, onSaved }: {
  s: State; dispatch: (a: Action) => void; idempotencyKey: string; saved: CreatedOrder | null; onSaved: (o: CreatedOrder) => void
}) {
  const [check, setCheck] = useState<OrderCheck | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const lines = s.lines.map((l) => ({ stockItemId: l.item.stockItemId, quantity: l.quantity }))
  const body = JSON.stringify({ customerId: s.customer!.customerId, lines })

  // Ask the server to check prices, stock and credit with the SAME rules the AI draft uses.
  useEffect(() => {
    const controller = new AbortController()
    postJson<OrderCheck>('/entry/check', JSON.parse(body), controller.signal)
      .then(setCheck)
      .catch((e: unknown) => { if (!controller.signal.aborted) setError(e instanceof Error ? e.message : String(e)) })
    return () => controller.abort()
  }, [body])

  const save = async () => {
    setSaving(true)
    setError(null)
    try {
      const created = await postJson<CreatedOrder>('/entry/orders', {
        idempotencyKey,
        customerId: s.customer!.customerId,
        customerPurchaseOrder: s.po || null,
        requiredDate: s.due || null,
        source: 'Manual',
        lines,
      })
      onSaved(created)
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <h3>Review and save</h3>
      <p><b>{s.customer!.customerName}</b> · PO {s.po || '(none)'} · required by {s.due || '(not set)'}</p>
      {!check && !error && <p className="sub">Checking prices, stock and credit…</p>}
      {check && <OrderCheckView check={check} />}
      {error && <p className="error">{error}</p>}
      {!saved && (
        <div className="row-btns">
          <button type="button" className="ghost" onClick={() => dispatch({ type: 'GO', step: 2 })}>Back</button>
          <button type="button" disabled={!check?.canSave || saving} onClick={() => void save()}>{saving ? 'Saving…' : 'Save order'}</button>
        </div>
      )}
    </>
  )
}
