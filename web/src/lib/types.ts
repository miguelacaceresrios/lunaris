export type Catalog = { categories: Category[]; products: Product[] }

export type Category = { id: string; name: string; slug: string }

export type Product = {
  id: string
  categoryId: string
  name: string
  slug: string
  description: string
  imageUrl?: string
  variants: Variant[]
}

export type Variant = {
  id: string
  sku: string
  name: string
  priceCents: number
  unitPriceCents: number
  discountPercent: number
  inStock: boolean
  lowStock: boolean
}

export type User = { id: string; email: string; role: 'customer' | 'admin' }

export type AuthResponse = { accessToken: string; expiresAt: string; user: User }

export type CartIssueCode = 'unavailable' | 'outOfStock' | 'insufficientStock' | 'priceChanged'

export type CartIssue = {
  variantId: string
  code: CartIssueCode
  currentUnitPriceCents?: number
  available?: number
}

export type PricedCart = {
  lines: { variantId: string; sku: string; name: string; quantity: number; listPriceCents: number; unitPriceCents: number; lineTotalCents: number }[]
  subtotalCents: number
  discountCents: number
  totalCents: number
  issues: CartIssue[]
  canCheckout: boolean
}

export type ShippingAddress = {
  recipientName: string
  phone: string
  addressLine: string
  city: string
  department: string
}

export type OrderStatus = 'pendingPayment' | 'paid' | 'shipped' | 'delivered' | 'cancelled' | 'expired'

export type Order = {
  id: string
  status: OrderStatus
  subtotalCents: number
  discountCents: number
  totalCents: number
  shippingAddress: ShippingAddress
  createdAt: string
  refundPending: boolean
  trackingCode?: string
  cancellationReason?: string
  lines: { variantId: string; sku: string; name: string; quantity: number; unitPriceCents: number; lineTotalCents: number }[]
}

export type OrderSummary = { id: string; status: OrderStatus; totalCents: number; itemCount: number; createdAt: string }
