export function Pager({ page, pageSize, total, onPage }: { page: number; pageSize: number; total: number; onPage: (p: number) => void }) {
  const pages = Math.max(1, Math.ceil(total / pageSize))
  const first = total === 0 ? 0 : (page - 1) * pageSize + 1
  const last = Math.min(page * pageSize, total)
  return (
    <div className="pager">
      <span>{first}–{last} of {total.toLocaleString('en-US')}</span>
      <button type="button" className="btn sm secondary" disabled={page <= 1} onClick={() => onPage(page - 1)}>Previous</button>
      <span>Page {page} of {pages}</span>
      <button type="button" className="btn sm secondary" disabled={page >= pages} onClick={() => onPage(page + 1)}>Next</button>
    </div>
  )
}
