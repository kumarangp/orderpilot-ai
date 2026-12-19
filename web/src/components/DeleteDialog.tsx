import { useEffect, useRef, useState } from 'react'
import { deleteJson, getJson } from '../api/client'
import type { DeleteCheck } from '../api/types'

// Delete with a check FIRST: the server says whether the record is in use (orders, invoices, branches)
// and why, so the user sees "Cannot delete: ..." instead of a database error.
// Uses the native <dialog> element: showModal() gives focus trapping and Escape-to-close for free.
export function DeleteDialog({ target, basePath, onClose, onDeleted }: {
  target: { id: number; name: string } | null
  basePath: string                                  // e.g. "/master/customers"
  onClose: () => void
  onDeleted: (name: string) => void
}) {
  const ref = useRef<HTMLDialogElement>(null)
  const [check, setCheck] = useState<DeleteCheck | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    const dialog = ref.current
    if (!dialog) return
    if (!target) { if (dialog.open) dialog.close(); return }
    setCheck(null); setError(null)
    dialog.showModal()
    const controller = new AbortController()
    getJson<DeleteCheck>(`${basePath}/${target.id}/delete-check`, controller.signal)
      .then(setCheck)
      .catch((e: unknown) => { if (!controller.signal.aborted) setError(e instanceof Error ? e.message : String(e)) })
    return () => controller.abort()
  }, [target, basePath])

  const confirm = async () => {
    if (!target) return
    setBusy(true)
    try {
      await deleteJson(`${basePath}/${target.id}`)
      onDeleted(target.name)
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))     // 409 from the server lands here too
    } finally {
      setBusy(false)
    }
  }

  const blocked = check && !check.canDelete
  return (
    <dialog ref={ref} className="dialog" onClose={onClose} aria-labelledby="del-title">
      <h2 id="del-title">{blocked ? 'Cannot delete' : `Delete ${target?.name ?? ''}?`}</h2>
      {!check && !error && <p className="muted">Checking where it is used…</p>}
      {check?.canDelete && <p>This removes it permanently. Nothing uses it yet, so no orders are affected.</p>}
      {blocked && <p>{check.reason}</p>}
      {error && <p className="err">{error}</p>}
      <div className="row-actions">
        <button type="button" className="btn secondary" onClick={onClose}>{blocked ? 'OK' : 'Cancel'}</button>
        {check?.canDelete && <button type="button" className="btn danger" disabled={busy} onClick={() => void confirm()}>{busy ? 'Deleting…' : 'Delete'}</button>}
      </div>
    </dialog>
  )
}
