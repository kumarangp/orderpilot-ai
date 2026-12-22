// A tiny typed wrapper around fetch. Every API call in the app goes through here,
// so error handling (ProblemDetails from ASP.NET Core) lives in one place.

// Day 6: errors keep the HTTP status and any per-field messages, so forms can show
// "Required." under the right input (ASP.NET Core sends them as { errors: { field: [msg] } }).
export class ApiError extends Error {
  readonly status: number
  readonly fieldErrors: Record<string, string>

  constructor(message: string, status: number, fieldErrors: Record<string, string> = {}) {
    super(message)
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

async function toError(res: Response): Promise<ApiError> {
  let message = `${res.status} ${res.statusText}`
  const fields: Record<string, string> = {}
  try {
    const problem = await res.json()
    message = problem.detail ?? problem.title ?? message
    if (problem.errors && typeof problem.errors === 'object') {
      for (const [key, value] of Object.entries(problem.errors)) {
        const name = key.replace(/^\$\./, '')                       // "$.creditLimit" -> "creditLimit"
        const field = name.charAt(0).toLowerCase() + name.slice(1)   // "CreditLimit" -> "creditLimit"
        fields[field] = Array.isArray(value) ? String(value[0]) : String(value)
      }
    }
  } catch {
    // body was not JSON; keep the status text
  }
  return new ApiError(message, res.status, fields)
}

async function send(method: string, path: string, body?: unknown, signal?: AbortSignal): Promise<Response> {
  const res = await fetch(`/api${path}`, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
    signal,
  })
  if (!res.ok) throw await toError(res)
  return res
}

export async function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  return (await (await send('GET', path, undefined, signal)).json()) as T
}

export async function postJson<T>(path: string, body: unknown, signal?: AbortSignal): Promise<T> {
  return (await (await send('POST', path, body, signal)).json()) as T
}

// PUT answers 204 No Content (master data) or 200 with JSON (order update, Day 8).
export async function putJson<T = void>(path: string, body: unknown): Promise<T> {
  const res = await send('PUT', path, body)
  return (res.status === 204 ? undefined : await res.json()) as T
}

// DELETE answers 204 No Content, so there is nothing to parse.

export async function deleteJson(path: string): Promise<void> {
  await send('DELETE', path)
}
