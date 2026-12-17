import { useCallback, useEffect, useState } from 'react'
import { getJson } from '../api/client'

interface ApiState<T> {
  data: T | null
  error: string | null
  loading: boolean
}

// Custom hook: wraps "load data from the API" so components only render.
// - useState holds data / error / loading
// - useEffect runs the request when `path` or `version` changes
// - AbortController cancels the request if the component unmounts (cleanup function)
// - useCallback keeps `reload` stable between renders
export function useApi<T>(path: string) {
  const [state, setState] = useState<ApiState<T>>({ data: null, error: null, loading: true })
  const [version, setVersion] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    setState((s) => ({ ...s, loading: true, error: null }))

    getJson<T>(path, controller.signal)
      .then((data) => setState({ data, error: null, loading: false }))
      .catch((err: unknown) => {
        if (controller.signal.aborted) return
        const message = err instanceof Error ? err.message : String(err)
        setState({ data: null, error: message, loading: false })
      })

    return () => controller.abort()
  }, [path, version])

  const reload = useCallback(() => setVersion((v) => v + 1), [])

  return { ...state, reload }
}
