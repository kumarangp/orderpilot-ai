import { useId, type ReactElement, cloneElement } from 'react'

// Label + input + error message, wired together for screen readers (htmlFor, aria-invalid).
export function Field({ label, error, required, hint, children }: {
  label: string
  error?: string
  required?: boolean
  hint?: string
  children: ReactElement<{ id?: string; 'aria-invalid'?: boolean }>
}) {
  const id = useId()
  return (
    <div className="field">
      <label htmlFor={id}>{label}{required && <span className="req"> *</span>}</label>
      {cloneElement(children, { id, 'aria-invalid': !!error })}
      {error ? <span className="err">{error}</span> : hint && <span className="hint">{hint}</span>}
    </div>
  )
}
