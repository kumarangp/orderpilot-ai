import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react'
import { useLocation } from 'react-router'
import Markdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { DraftOrderCard } from '../components/DraftOrderCard'
import { OrderChangeCard } from '../components/OrderChangeCard'
import { useChatStream, type ChatMessage } from '../hooks/useChatStream'

const SUGGESTIONS = [
  'Who were our top 5 customers last quarter?',
  'Which orders are still not shipped?',
  'Which stock items should we reorder?',
  'Show sales by month for 2015',
  'What is in order 73595?',
  "What is Tailspin Toys (Jessie, ND)'s credit limit?",
  'How long do customers have to return damaged goods?',
  'Can the customer of order 73420 still return it?',
  'Create an order for Tailspin Toys (Head Office): 20 USB rocket launchers (Gray) and 10 brown shipping cartons 356x229x229mm, PO TT-4471',
]

export default function ChatPage() {
  const { messages, busy, send, stop, clear, setOutcome } = useChatStream()
  // The Traditional way page can hand over the same customer email: it arrives as router state.
  const location = useLocation()
  const [input, setInput] = useState(() => (location.state as { prompt?: string } | null)?.prompt ?? '')
  const endRef = useRef<HTMLDivElement>(null)

  // Keep the newest message in view while the answer streams in
  useEffect(() => {
    endRef.current?.scrollIntoView({ behavior: 'smooth', block: 'end' })
  }, [messages])

  const submit = (e?: FormEvent) => {
    e?.preventDefault()
    if (!input.trim() || busy) return
    void send(input)
    setInput('')
  }

  // Enter sends, Shift+Enter makes a new line
  const onKey = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault()   // stop the textarea adding a new line
      submit()
    }
  }

  return (
    <main className="chat">
      <div className="chat-head">
        <div>
          <h1>Ask OrderPilot</h1>
          <p className="sub">Gemini picks the right data tool, our API runs it on the read-only login, and the answer streams back.</p>
        </div>
        {messages.length > 0 && (
          <button type="button" className="ghost" onClick={clear} disabled={busy}>New chat</button>
        )}
      </div>

      <section className="thread">
        {messages.length === 0 && (
          <div className="suggest">
            <p className="sub">Try one of these:</p>
            {SUGGESTIONS.map((s) => (
              <button key={s} type="button" className="ghost" onClick={() => void send(s)}>{s}</button>
            ))}
          </div>
        )}
        {messages.map((m) => <Bubble key={m.id} m={m} onOutcome={(note) => setOutcome(m.id, note)} />)}
        <div ref={endRef} />
      </section>

      <form className="ask" onSubmit={submit}>
        <textarea
          id="chat-input"
          rows={input.includes('\n') ? 8 : 2}
          value={input}
          placeholder="Ask about customers, orders, stock or sales…"
          onChange={(e) => setInput(e.target.value)}
          onKeyDown={onKey}
          maxLength={2000}
        />
        {busy ? (
          <button type="button" onClick={stop}>Stop</button>
        ) : (
          <button type="submit" disabled={!input.trim()}>Send</button>
        )}
      </form>
    </main>
  )
}

function Bubble({ m, onOutcome }: { m: ChatMessage; onOutcome: (note: string) => void }) {
  if (m.role === 'user') return <div className="bubble user">{m.content}</div>

  return (
    <div className="bubble bot">
      {m.tools.length > 0 && (
        <div className="toolchips">
          {m.tools.map((t, i) => (
            <span key={i} className="toolchip" title={t.args}>
              {t.tool}({formatArgs(t.args)})
            </span>
          ))}
        </div>
      )}
      {m.status === 'error' ? (
        <p className="error">{m.content}</p>
      ) : m.content ? (
        <div className="md"><Markdown remarkPlugins={[remarkGfm]}>{m.content}</Markdown></div>
      ) : (
        m.status === 'streaming' && <p className="typing"><span /><span /><span /></p>
      )}
      {m.draft && <DraftOrderCard draft={m.draft} startedAt={m.startedAt} onOutcome={onOutcome} />}
      {m.change && <OrderChangeCard change={m.change} onOutcome={onOutcome} />}
      {m.status === 'stopped' && <p className="sub">Stopped.</p>}
      {m.status === 'done' && m.ms !== undefined && (
        <p className="meta">
          {(m.ms / 1000).toFixed(1)} s{m.tokens ? ` · ${m.tokens.toLocaleString()} tokens` : ''} · {m.tools.length} tool call{m.tools.length === 1 ? '' : 's'}
        </p>
      )}
    </div>
  )
}

// {"period":"last-quarter","top":5}  ->  period: last-quarter, top: 5
function formatArgs(json: string) {
  try {
    return Object.entries(JSON.parse(json) as Record<string, unknown>).map(([k, v]) => `${k}: ${v !== null && typeof v === 'object' ? JSON.stringify(v) : v}`).join(', ')
  } catch {
    return json
  }
}
