import { useCallback, useEffect, useState } from 'react'
import { getJson } from '../api/client'

interface ApiState<T> {
  data: T | null
  error: string | null
  loading: boolean
  ms: number | null
}

// Custom hook: wraps "load data from the API" so components only render.
// - useState holds data / error / loading / timing
// - useEffect runs the request when `path` or `version` changes
// - path = null means "nothing to load yet" (e.g. a form not submitted)
// - AbortController cancels the request if the path changes or the component unmounts
// - useCallback keeps `reload` stable between renders
export function useApi<T>(path: string | null) {
  const [state, setState] = useState<ApiState<T>>({ data: null, error: null, loading: path !== null, ms: null })
  const [version, setVersion] = useState(0)

  useEffect(() => {
    if (path === null) return
    const controller = new AbortController()
    const started = performance.now()
    setState((s) => ({ ...s, loading: true, error: null }))

    getJson<T>(path, controller.signal)
      .then((data) => setState({ data, error: null, loading: false, ms: Math.round(performance.now() - started) }))
      .catch((err: unknown) => {
        if (controller.signal.aborted) return
        const message = err instanceof Error ? err.message : String(err)
        setState({ data: null, error: message, loading: false, ms: null })
      })

    return () => controller.abort()
  }, [path, version])

  const reload = useCallback(() => setVersion((v) => v + 1), [])

  return { ...state, reload }
}
