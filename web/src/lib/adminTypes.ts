import type { Category, Order, OrderStatus } from './types'

export type AdminOrderSummary = {
  id: string
  status: OrderStatus
  totalCents: number
  itemCount: number
  customerEmail: string
  recipientName: string
  city: string
  refundPending: boolean
  createdAt: string
}

export type AdminOrderPage = { orders: AdminOrderSummary[]; page: number; pageCount: number; toShip: number; refundsPending: number }

export type RefundReason = 'orderCancelled' | 'alreadyPaid' | 'stockUnavailable' | 'amountMismatch' | 'cancelledByShop'

export type AdminPayment = {
  id: string
  orderId: string
  transactionId: string
  amountCents: number
  outcome: 'applied' | 'refundPending' | 'refunded'
  refundReason?: RefundReason
  receivedAt: string
  refundedAt?: string
}

export type AdminOrder = { order: Order; customerEmail: string; shippedAt?: string; deliveredAt?: string; payments: AdminPayment[] }

export type AdminRefund = { payment: AdminPayment; customerEmail: string }

export type AdminVariant = {
  id: string
  sku: string
  name: string
  priceCents: number
  discountPercent: number
  isActive: boolean
  onHand: number
  reserved: number
}

export type AdminProduct = {
  id: string
  categoryId: string
  name: string
  slug: string
  description: string
  imageUrl?: string
  isActive: boolean
  variants: AdminVariant[]
}

export type AdminCatalog = { categories: Category[]; products: AdminProduct[] }

export const refundReasonLabel: Record<RefundReason, string> = {
  orderCancelled: 'El pedido estaba cancelado',
  alreadyPaid: 'El pedido ya estaba pagado',
  stockUnavailable: 'Se agotó antes de que llegara el pago',
  amountMismatch: 'El valor no coincide con el total',
  cancelledByShop: 'Cancelaste el pedido después del pago',
}
