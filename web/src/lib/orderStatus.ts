import type { OrderStatus } from './types'

export const statusLabel: Record<OrderStatus, string> = {
  pendingPayment: 'Pendiente de pago',
  paid: 'Pagado',
  shipped: 'Enviado',
  delivered: 'Entregado',
  cancelled: 'Cancelado',
  expired: 'Expirado',
}

export const dateFormat = new Intl.DateTimeFormat('es-CO', { dateStyle: 'medium', timeStyle: 'short' })
