import { useId, useState, type KeyboardEvent } from 'react'
import { useApi } from '../hooks/useApi'
import { useDebounce } from '../hooks/useDebounce'

export interface Option {
  id: number
  label: string
  sub?: string
}

interface Props<T> {
  label: string
  placeholder?: string
  value: Option | null
  onChange: (option: Option | null, row: T | null) => void
  path: (term: string) => string          // API path for a search term
  toOption: (row: T) => Option
  minLength?: number
  error?: string
  required?: boolean
}

// A searchable dropdown ("combobox"): type a few letters, pick from the results.
// Generic over the row type T, so the same component searches customers, items and cities.
// Debounced, so typing "tailspin" sends one request instead of eight.
export function SearchSelect<T>({ label, placeholder, value, onChange, path, toOption, minLength = 2, error, required }: Props<T>) {
  const id = useId()
  const [text, setText] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)
  const term = useDebounce(text.trim(), 300)
  const results = useApi<T[]>(open && term.length >= minLength ? path(term) : null)
  const rows = results.data ?? []

  const pick = (row: T) => {
    onChange(toOption(row), row)
    setText('')
    setOpen(false)
  }

  // Keyboard: arrows move, Enter picks, Escape closes (works without a mouse).
  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (!open || rows.length === 0) return
    if (e.key === 'ArrowDown') { e.preventDefault(); setActive((a) => Math.min(a + 1, rows.length - 1)) }
    else if (e.key === 'ArrowUp') { e.preventDefault(); setActive((a) => Math.max(a - 1, 0)) }
    else if (e.key === 'Enter') { e.preventDefault(); pick(rows[Math.min(active, rows.length - 1)]) }
    else if (e.key === 'Escape') setOpen(false)
  }

  return (
    <div className="field combo">
      <label htmlFor={id}>{label}{required && <span className="req"> *</span>}</label>
      {value && !open ? (
        <div className="combo-value">
          <span>{value.label}{value.sub && <small> · {value.sub}</small>}</span>
          <button type="button" className="btn sm secondary" onClick={() => { onChange(null, null); setOpen(true) }}>Change</button>
        </div>
      ) : (
        <input
          id={id}
          className="input"
          role="combobox"
          aria-expanded={open}
          aria-controls={`${id}-list`}
          autoComplete="off"
          placeholder={placeholder ?? `Type ${minLength}+ letters…`}
          value={text}
          onChange={(e) => { setText(e.target.value); setOpen(true); setActive(0) }}
          onFocus={() => setOpen(true)}
          onBlur={() => setTimeout(() => setOpen(false), 150)}   // let a click on a result land first
          onKeyDown={onKeyDown}
        />
      )}
      {open && term.length >= minLength && (
        <ul className="combo-list" id={`${id}-list`} role="listbox">
          {results.loading && <li className="muted">Searching…</li>}
          {results.error && <li className="err">{results.error}</li>}
          {!results.loading && !results.error && rows.length === 0 && <li className="muted">No matches</li>}
          {rows.map((row, i) => {
            const o = toOption(row)
            return (
              <li key={o.id} role="option" aria-selected={i === active}>
                <button type="button" className={i === active ? 'on' : ''} onMouseDown={(e) => e.preventDefault()} onClick={() => pick(row)}>
                  <span>{o.label}</span>{o.sub && <small>{o.sub}</small>}
                </button>
              </li>
            )
          })}
        </ul>
      )}
      {error && <span className="err">{error}</span>}
    </div>
  )
}
