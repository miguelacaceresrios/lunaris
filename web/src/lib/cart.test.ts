import { describe, expect, it } from 'vitest'
import { acceptPriceChanges, addItem, estimatedTotal, MAX_QUANTITY, resolveStockIssue, setQuantity } from './cart'

describe('cart', () => {
  it('adding the same variant twice increases its quantity', () => {
    const lines = addItem(addItem([], 'a', 1000), 'a', 1000, 2)
    expect(lines).toEqual([{ variantId: 'a', quantity: 3, knownUnitPriceCents: 1000 }])
  })

  it('keeps the price seen the first time an item was added', () => {
    const lines = addItem(addItem([], 'a', 1000), 'a', 1200)
    expect(lines[0].knownUnitPriceCents).toBe(1000)
  })

  it('caps quantities and removes lines set to zero', () => {
    expect(setQuantity([{ variantId: 'a', quantity: 1, knownUnitPriceCents: 1 }], 'a', 500)[0].quantity).toBe(MAX_QUANTITY)
    expect(setQuantity([{ variantId: 'a', quantity: 1, knownUnitPriceCents: 1 }], 'a', 0)).toEqual([])
  })

  it('accepting price changes updates only the affected lines', () => {
    const lines = [
      { variantId: 'a', quantity: 1, knownUnitPriceCents: 1000 },
      { variantId: 'b', quantity: 1, knownUnitPriceCents: 500 },
    ]
    const updated = acceptPriceChanges(lines, [{ variantId: 'a', code: 'priceChanged', currentUnitPriceCents: 1200 }])
    expect(updated.map((l) => l.knownUnitPriceCents)).toEqual([1200, 500])
  })

  it('stock issues drop or cap the line', () => {
    const lines = [
      { variantId: 'a', quantity: 5, knownUnitPriceCents: 100 },
      { variantId: 'b', quantity: 5, knownUnitPriceCents: 100 },
    ]
    const capped = resolveStockIssue(lines, { variantId: 'a', code: 'insufficientStock', available: 2 })
    const dropped = resolveStockIssue(capped, { variantId: 'b', code: 'outOfStock', available: 0 })
    expect(dropped).toEqual([{ variantId: 'a', quantity: 2, knownUnitPriceCents: 100 }])
  })

  it('estimates the total from the prices the customer saw', () => {
    expect(estimatedTotal([{ variantId: 'a', quantity: 3, knownUnitPriceCents: 1500 }])).toBe(4500)
  })
})
