import { useMemo, useState, type ReactNode } from 'react'

export interface Column<T> {
  key: keyof T & string
  label: string
  align?: 'left' | 'right'
  render?: (row: T) => ReactNode
}

interface DataTableProps<T> {
  rows: T[]
  columns: Column<T>[]
  rowKey: (row: T) => string | number
  empty?: string
}

// Generic, reusable table: works for any row type T (TypeScript generics).
// Click a header to sort; useMemo re-sorts only when rows or the sort choice change.
export function DataTable<T>({ rows, columns, rowKey, empty = 'No rows.' }: DataTableProps<T>) {
  const [sort, setSort] = useState<{ key: keyof T; dir: 1 | -1 } | null>(null)

  const sorted = useMemo(() => {
    if (!sort) return rows
    return [...rows].sort((a, b) => {
      const x = a[sort.key]
      const y = b[sort.key]
      if (x === y) return 0
      return (x > y ? 1 : -1) * sort.dir
    })
  }, [rows, sort])

  const toggle = (key: keyof T) =>
    setSort((s) => (s?.key === key ? { key, dir: s.dir === 1 ? -1 : 1 } : { key, dir: 1 }))

  if (rows.length === 0) return <p className="sub">{empty}</p>

  return (
    <div className="scroll">
      <table className="grid-table">
        <thead>
          <tr>
            {columns.map((c) => (
              <th key={c.key} className={c.align === 'right' ? 'num' : ''}>
                <button type="button" className="th-btn" onClick={() => toggle(c.key)}>
                  {c.label}
                  {sort?.key === c.key ? (sort.dir === 1 ? ' ▲' : ' ▼') : ''}
                </button>
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {sorted.map((row) => (
            <tr key={rowKey(row)}>
              {columns.map((c) => (
                <td key={c.key} className={c.align === 'right' ? 'num' : ''}>
                  {c.render ? c.render(row) : String(row[c.key] ?? '')}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export const money = (n: number) =>
  n.toLocaleString('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 0 })
export const day = (iso: string) => iso.slice(0, 10)
