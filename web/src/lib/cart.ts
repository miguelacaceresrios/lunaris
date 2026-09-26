import type { CartIssue } from './types'

export const MAX_QUANTITY = 99
export const MAX_LINES = 50

// knownUnitPriceCents is the price the customer saw when adding the item. The server compares it
// with the current price to warn about changes; it is never used to charge.
export type CartLine = { variantId: string; quantity: number; knownUnitPriceCents: number }

export function addItem(lines: CartLine[], variantId: string, unitPriceCents: number, quantity = 1): CartLine[] {
  const existing = lines.find((l) => l.variantId === variantId)
  if (existing) {
    return setQuantity(lines, variantId, existing.quantity + quantity)
  }
  if (lines.length >= MAX_LINES) return lines
  return [...lines, { variantId, quantity: clamp(quantity), knownUnitPriceCents: unitPriceCents }]
}

export function setQuantity(lines: CartLine[], variantId: string, quantity: number): CartLine[] {
  if (quantity <= 0) return lines.filter((l) => l.variantId !== variantId)
  return lines.map((l) => (l.variantId === variantId ? { ...l, quantity: clamp(quantity) } : l))
}

// The customer reviewed the new prices: from now on these are the prices they have seen.
export function acceptPriceChanges(lines: CartLine[], issues: CartIssue[]): CartLine[] {
  const newPrices = new Map(
    issues.filter((i) => i.code === 'priceChanged' && i.currentUnitPriceCents !== undefined).map((i) => [i.variantId, i.currentUnitPriceCents!]),
  )
  return lines.map((l) => (newPrices.has(l.variantId) ? { ...l, knownUnitPriceCents: newPrices.get(l.variantId)! } : l))
}

// Applies the fix for a stock issue: drop unavailable items, cap the rest to what is left.
export function resolveStockIssue(lines: CartLine[], issue: CartIssue): CartLine[] {
  switch (issue.code) {
    case 'unavailable':
    case 'outOfStock':
      return setQuantity(lines, issue.variantId, 0)
    case 'insufficientStock':
      return setQuantity(lines, issue.variantId, issue.available ?? 0)
    default:
      return lines
  }
}

export function itemCount(lines: CartLine[]): number {
  return lines.reduce((sum, l) => sum + l.quantity, 0)
}

// Only an estimate for offline use; the real total always comes from the server.
export function estimatedTotal(lines: CartLine[]): number {
  return lines.reduce((sum, l) => sum + l.knownUnitPriceCents * l.quantity, 0)
}

function clamp(quantity: number): number {
  return Math.min(Math.max(Math.trunc(quantity), 1), MAX_QUANTITY)
}
