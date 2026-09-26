import type { AuthResponse } from './types'

export type Problem = { title?: string; status?: number; errors?: Record<string, string[]>; [key: string]: unknown }

export class ApiError extends Error {
  readonly status: number
  readonly problem: Problem

  constructor(status: number, problem: Problem) {
    super(problem.title ?? `Error ${status}`)
    this.status = status
    this.problem = problem
  }
}

// fetch rejects (instead of returning a response) when there is no connection at all.
export class OfflineError extends Error {
  constructor() {
    super('Sin conexión')
  }
}

let accessToken: string | null = null
let sessionListener: (auth: AuthResponse | null) => void = () => {}

export function onSessionChange(listener: (auth: AuthResponse | null) => void) {
  sessionListener = listener
}

export function setSession(auth: AuthResponse | null) {
  accessToken = auth?.accessToken ?? null
  sessionListener(auth)
}

let refreshing: Promise<boolean> | null = null

// The refresh token rotates on every use, so two tabs refreshing at once would look like token
// reuse and end the session. The Web Locks API makes tabs take turns.
export function refreshSession(): Promise<boolean> {
  refreshing ??= (async () => {
    const run = async () => {
      const response = await fetch('/api/auth/refresh', { method: 'POST' })
      if (!response.ok) {
        setSession(null)
        return false
      }
      setSession(await response.json())
      return true
    }

    try {
      return 'locks' in navigator ? await navigator.locks.request('lunaris-refresh', run) : await run()
    } catch {
      return false
    } finally {
      refreshing = null
    }
  })()
  return refreshing
}

type RequestOptions = { method?: string; body?: unknown; headers?: Record<string, string> }

export async function request<T>(path: string, options: RequestOptions = {}, retried = false): Promise<T> {
  const headers: Record<string, string> = { ...options.headers }
  if (options.body !== undefined) headers['Content-Type'] = 'application/json'
  if (accessToken) headers.Authorization = `Bearer ${accessToken}`

  let response: Response
  try {
    response = await fetch(path, {
      method: options.method ?? 'GET',
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
    })
  } catch {
    throw new OfflineError()
  }

  // Access tokens last 10 minutes; renew once and repeat the call.
  if (response.status === 401 && accessToken && !retried && (await refreshSession())) {
    return request<T>(path, options, true)
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as Problem
    throw new ApiError(response.status, problem)
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

export function describeError(error: unknown): string {
  if (error instanceof OfflineError) return 'No hay conexión. Intenta de nuevo cuando tengas señal.'
  if (error instanceof ApiError) {
    if (error.status === 429) return 'Demasiados intentos. Espera un minuto.'
    const firstValidation = error.problem.errors && Object.values(error.problem.errors)[0]?.[0]
    return firstValidation ?? error.message
  }
  return 'Algo salió mal. Intenta de nuevo.'
}
