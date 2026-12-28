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

// The API answers in English; customers read Spanish. Unknown messages fall back to one per status,
// so raw API text never reaches the screen.
const messages: Record<string, string> = {
  'Invalid email or password.': 'El correo o la contraseña no coinciden.',
  'Email is already registered.': 'Ese correo ya tiene una cuenta. Entra con tu contraseña.',
  'Session expired. Log in again.': 'Tu sesión terminó. Entra de nuevo.',
  'This order can no longer be paid.': 'Este pedido ya no se puede pagar.',
  'Only paid orders can be shipped.': 'Solo se pueden enviar pedidos pagados.',
  'Only shipped orders can be delivered.': 'Solo se pueden entregar pedidos enviados.',
  "Only paid orders that haven't been shipped can be cancelled.": 'Solo se pueden cancelar pedidos pagados que no se han enviado.',
  'This payment has no pending refund.': 'Ese reembolso ya estaba registrado.',
  'There is already a category with that name.': 'Ya hay una categoría con ese nombre.',
  'There is already a product with that name.': 'Ya hay un producto con ese nombre.',
  'The name needs at least one letter or digit.': 'El nombre necesita al menos una letra o un número.',
  'That SKU is already in use.': 'Ese SKU ya está en uso.',
  'Those units are reserved by orders waiting for payment.': 'Esas unidades están apartadas por pedidos que esperan el pago.',
  "Payments aren't configured.": 'Por ahora no podemos recibir pagos. Intenta más tarde.',
}

const messagesByStatus: Record<number, string> = {
  400: 'Revisa los datos e intenta de nuevo.',
  401: 'Entra a tu cuenta para continuar.',
  403: 'Tu cuenta no tiene acceso a esta parte.',
  404: 'No encontramos lo que buscas.',
  409: 'Algo cambió mientras tanto. Revisa e intenta de nuevo.',
  422: 'Revisa los datos e intenta de nuevo.',
  429: 'Demasiados intentos. Espera un minuto.',
}

export function describeError(error: unknown): string {
  if (error instanceof OfflineError) return 'No hay conexión. Intenta de nuevo cuando tengas señal.'
  const known = error instanceof ApiError && (messages[error.problem.title ?? ''] ?? messagesByStatus[error.status])
  return known || 'Algo salió mal. Intenta de nuevo.'
}
