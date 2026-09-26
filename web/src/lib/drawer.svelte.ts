import { addToCart } from './state.svelte'

// The mini cart that slides in after adding something.
export const drawer = $state<{ open: boolean; variantId: string | null; quantity: number }>({
  open: false,
  variantId: null,
  quantity: 0,
})

export function addAndShow(variantId: string, unitPriceCents: number, quantity = 1) {
  addToCart(variantId, unitPriceCents, quantity)
  drawer.variantId = variantId
  drawer.quantity = quantity
  drawer.open = true
}

export function closeDrawer() {
  drawer.open = false
}
