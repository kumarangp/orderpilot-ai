import { useEffect, useState } from 'react'

// Returns `value`, but only after it has stopped changing for `ms` milliseconds.
// Used by the search boxes so typing "rocket" sends 1 request, not 6.
export function useDebounce<T>(value: T, ms = 300): T {
  const [debounced, setDebounced] = useState(value)
  useEffect(() => {
    const id = setTimeout(() => setDebounced(value), ms)
    return () => clearTimeout(id)            // a new keystroke cancels the pending update
  }, [value, ms])
  return debounced
}
