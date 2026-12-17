// A tiny typed wrapper around fetch. Every API call in the app goes through here,
// so error handling (ProblemDetails from ASP.NET Core) lives in one place.
export async function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const res = await fetch(`/api${path}`, { signal })
  if (!res.ok) {
    let message = `${res.status} ${res.statusText}`
    try {
      const problem = await res.json()
      message = problem.detail ?? problem.title ?? message
    } catch {
      // body was not JSON; keep the status text
    }
    throw new Error(message)
  }
  return (await res.json()) as T
}
