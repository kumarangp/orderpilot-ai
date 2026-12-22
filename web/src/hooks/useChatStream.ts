import { useCallback, useRef, useState } from 'react'
import type { OrderDraft, OrderUpdatePreview } from '../api/types'

export interface ToolCall {
  tool: string
  args: string
}

export interface ChatMessage {
  id: string
  role: 'user' | 'assistant'
  content: string
  tools: ToolCall[]
  status: 'streaming' | 'done' | 'error' | 'stopped'
  tokens?: number | null
  ms?: number
  draft?: OrderDraft          // an AI order draft waiting for the user's Confirm
  change?: OrderUpdatePreview // Day 8: an AI change to a saved order, waiting for Confirm
  outcome?: string            // Day 8: what the user did with the card (sent to the AI with the history)
  startedAt: number           // when the question was sent (to time "question -> saved order")
}

// One server-sent event from POST /api/chat (matches ChatStreamEvent in OrderPilot.Core)
interface StreamEvent {
  type: 'text' | 'tool' | 'done' | 'error' | 'draft' | 'orderChange'
  text?: string
  tool?: string
  args?: string
  tokens?: number
  ms?: number
  message?: string
  draft?: OrderDraft
  change?: OrderUpdatePreview
}

const newId = () => crypto.randomUUID()

// Custom hook that owns the whole conversation:
// - useState  : the message list and the "busy" flag
// - useRef    : the AbortController for the Stop button (changing it must NOT re-render)
// - useCallback: stable send/stop functions for child components
// - fetch + ReadableStream: reads the server-sent events as they arrive
export function useChatStream() {
  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [busy, setBusy] = useState(false)
  const abortRef = useRef<AbortController | null>(null)

  // Immutable update of one message (React needs a new object to notice the change)
  const patch = (id: string, fn: (m: ChatMessage) => ChatMessage) =>
    setMessages((list) => list.map((m) => (m.id === id ? fn(m) : m)))

  const send = useCallback(
    async (text: string) => {
      const question = text.trim()
      if (!question || busy) return

      const startedAt = Date.now()
      const user: ChatMessage = { id: newId(), role: 'user', content: question, tools: [], status: 'done', startedAt }
      const reply: ChatMessage = { id: newId(), role: 'assistant', content: '', tools: [], status: 'streaming', startedAt }

      // History sent to the API: previous finished turns + the new question
      const history = [...messages, user]
        .filter((m) => m.status === 'done' && m.content)
        .slice(-20)
        // Day 8: the AI can't see the cards, so tell it what happened to them ("saved as sales order #73652"),
        // otherwise a later "change the date" makes it draft a NEW order (a duplicate).
        .map((m) => ({ role: m.role, content: m.outcome ? `${m.content}\n\n[${m.outcome}]` : m.content }))

      setMessages((list) => [...list, user, reply])
      setBusy(true)
      const controller = new AbortController()
      abortRef.current = controller

      try {
        const res = await fetch('/api/chat', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ messages: history }),
          signal: controller.signal,
        })

        if (!res.ok || !res.body) {
          let msg = `${res.status} ${res.statusText}`
          if (res.status === 429) msg = 'Too many questions in a minute (limit 10). Wait a moment and try again.'
          else {
            try {
              const p = await res.json()
              msg = p.detail ?? p.title ?? msg
            } catch {
              /* not JSON */
            }
          }
          patch(reply.id, (m) => ({ ...m, status: 'error', content: msg }))
          return
        }

        // Read the stream chunk by chunk. Events are separated by a blank line ("\n\n").
        const reader = res.body.getReader()
        const decoder = new TextDecoder()
        let buffer = ''

        for (;;) {
          const { done, value } = await reader.read()
          if (done) break
          buffer += decoder.decode(value, { stream: true })

          let sep: number
          while ((sep = buffer.indexOf('\n\n')) >= 0) {
            const raw = buffer.slice(0, sep)
            buffer = buffer.slice(sep + 2)
            const line = raw.split('\n').find((l) => l.startsWith('data: '))
            if (!line) continue
            const evt = JSON.parse(line.slice(6)) as StreamEvent

            if (evt.type === 'text') patch(reply.id, (m) => ({ ...m, content: m.content + (evt.text ?? '') }))
            else if (evt.type === 'tool') patch(reply.id, (m) => ({ ...m, tools: [...m.tools, { tool: evt.tool ?? '', args: evt.args ?? '' }] }))
            else if (evt.type === 'draft') patch(reply.id, (m) => ({ ...m, draft: evt.draft }))
            else if (evt.type === 'orderChange') patch(reply.id, (m) => ({ ...m, change: evt.change }))
            else if (evt.type === 'done') patch(reply.id, (m) => ({ ...m, status: 'done', tokens: evt.tokens, ms: evt.ms }))
            else if (evt.type === 'error') patch(reply.id, (m) => ({ ...m, status: 'error', content: evt.message ?? 'Something went wrong.' }))
          }
        }
        // Stream ended without a "done" event (e.g. connection dropped)
        patch(reply.id, (m) => (m.status === 'streaming' ? { ...m, status: 'done' } : m))
      } catch (err) {
        if (controller.signal.aborted) patch(reply.id, (m) => ({ ...m, status: 'stopped' }))
        else patch(reply.id, (m) => ({ ...m, status: 'error', content: err instanceof Error ? err.message : String(err) }))
      } finally {
        setBusy(false)
        abortRef.current = null
      }
    },
    [messages, busy],
  )

  const stop = useCallback(() => abortRef.current?.abort(), [])
  const clear = useCallback(() => setMessages([]), [])
  // Day 8: a card reports what the user did with it (confirmed as order #N / discarded)
  const setOutcome = useCallback((id: string, outcome: string) => patch(id, (m) => ({ ...m, outcome })), [])

  return { messages, busy, send, stop, clear, setOutcome }
}
