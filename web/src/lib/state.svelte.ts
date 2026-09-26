import { onSessionChange, refreshSession, request, setSession } from './api'
import * as cartOps from './cart'
import type { CartLine } from './cart'
import { load, save } from './storage'
import type { AuthResponse, Catalog, PricedCart, Product, User, Variant } from './types'

const CART_KEY = 'lunaris.cart.v1'

export const connection = $state({ online: navigator.onLine })

export const session = $state<{ user: User | null; ready: boolean }>({ user: null, ready: false })

export const catalog = $state<{ data: Catalog | null; failed: boolean }>({ data: null, failed: false })

export const cart = $state<{ lines: CartLine[] }>({ lines: load<CartLine[]>(CART_KEY, []) })

onSessionChange((auth) => {
  session.user = auth?.user ?? null
})

// ---------- session ----------

export async function restoreSession() {
  if (navigator.onLine) await refreshSession()
  session.ready = true
  if (session.user) await syncCartAfterLogin()
}

export async function login(email: string, password: string) {
  setSession(await request<AuthResponse>('/api/auth/login', { method: 'POST', body: { email, password } }))
  await syncCartAfterLogin()
}

export async function register(email: string, password: string) {
  setSession(await request<AuthResponse>('/api/auth/register', { method: 'POST', body: { email, password } }))
  await pushCart()
}

export async function logout() {
  await request('/api/auth/logout', { method: 'POST' }).catch(() => {})
  setSession(null)
}

// ---------- catalog ----------

export async function loadCatalog() {
  try {
    catalog.data = await request<Catalog>('/api/catalog')
    catalog.failed = false
  } catch {
    catalog.failed = catalog.data === null
  }
}

export function findVariant(variantId: string): { product: Product; variant: Variant } | null {
  for (const product of catalog.data?.products ?? []) {
    const variant = product.variants.find((v) => v.id === variantId)
    if (variant) return { product, variant }
  }
  return null
}

// ---------- cart ----------

export function updateCart(change: (lines: CartLine[]) => CartLine[]) {
  cart.lines = change(cart.lines)
  save(CART_KEY, cart.lines)
  scheduleCartSync()
}

export const addToCart = (variantId: string, unitPriceCents: number, quantity = 1) =>
  updateCart((lines) => cartOps.addItem(lines, variantId, unitPriceCents, quantity))

export const setCartQuantity = (variantId: string, quantity: number) =>
  updateCart((lines) => cartOps.setQuantity(lines, variantId, quantity))

export function clearCart() {
  cart.lines = []
  save(CART_KEY, [])
}

// Server prices for the current cart. Logged-in customers also store it, so it follows them.
export async function priceCart(): Promise<PricedCart> {
  const body = { lines: cart.lines }
  return session.user
    ? request<PricedCart>('/api/cart', { method: 'PUT', body })
    : request<PricedCart>('/api/cart/quote', { method: 'POST', body })
}

let syncTimer: ReturnType<typeof setTimeout> | undefined

function scheduleCartSync() {
  clearTimeout(syncTimer)
  syncTimer = setTimeout(() => void pushCart(), 800)
}

// Called on every change and when the connection comes back. Failing is fine: the cart stays on
// the device and the next sync sends the whole thing.
export async function pushCart() {
  if (!session.user || !navigator.onLine) return
  await request('/api/cart', { method: 'PUT', body: { lines: cart.lines } }).catch(() => {})
}

// On a new device the local cart is empty, so the one saved on the server is used.
// Otherwise the cart on this device wins (see ADR 0002).
async function syncCartAfterLogin() {
  if (cart.lines.length > 0) {
    await pushCart()
    return
  }

  const server = await request<PricedCart>('/api/cart').catch(() => null)
  if (server && server.lines.length > 0) {
    cart.lines = server.lines.map((l) => ({ variantId: l.variantId, quantity: l.quantity, knownUnitPriceCents: l.unitPriceCents }))
    save(CART_KEY, cart.lines)
  }
}

window.addEventListener('online', () => {
  connection.online = true
  void loadCatalog()
  void pushCart()
})
window.addEventListener('offline', () => {
  connection.online = false
})
