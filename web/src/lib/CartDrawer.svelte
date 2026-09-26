<script lang="ts">
  import { fade, fly } from 'svelte/transition'
  import Icon from './Icon.svelte'
  import ProductImage from './ProductImage.svelte'
  import { estimatedTotal, itemCount } from './cart'
  import { closeDrawer, drawer } from './drawer.svelte'
  import { formatCop } from './money'
  import { cart, findVariant, session } from './state.svelte'

  const added = $derived(drawer.variantId ? findVariant(drawer.variantId) : null)
  const count = $derived(itemCount(cart.lines))
  const total = $derived(estimatedTotal(cart.lines))
  const wide = typeof matchMedia === 'function' && matchMedia('(min-width: 820px)').matches

  let closeButton: HTMLButtonElement | undefined = $state()

  $effect(() => {
    if (drawer.open) closeButton?.focus()
  })

  function onKey(event: KeyboardEvent) {
    if (event.key === 'Escape' && drawer.open) closeDrawer()
  }
</script>

<svelte:window onkeydown={onKey} />

{#if drawer.open && added}
  <div class="drawer-backdrop" transition:fade={{ duration: 180 }} onclick={closeDrawer} aria-hidden="true"></div>
  <div
    class="drawer"
    role="dialog"
    aria-modal="true"
    aria-labelledby="drawer-title"
    transition:fly={wide ? { x: 420, duration: 260, opacity: 1 } : { y: 420, duration: 260, opacity: 1 }}
  >
    <header class="drawer-head">
      <p id="drawer-title"><span class="ok-dot"><Icon name="check" size={14} /></span> Agregado a tu carrito</p>
      <button class="icon-button" bind:this={closeButton} onclick={closeDrawer} aria-label="Cerrar"><Icon name="close" /></button>
    </header>

    <div class="drawer-item">
      <ProductImage name={added.product.name} url={added.product.imageUrl} size="thumb" />
      <div>
        <p class="drawer-name">{added.product.name}</p>
        {#if added.product.variants.length > 1}<p class="muted small">{added.variant.name}</p>{/if}
        <p class="small">{drawer.quantity} × {formatCop(added.variant.unitPriceCents)}</p>
      </div>
    </div>

    <div class="drawer-total">
      <span>Tu carrito · {count} {count === 1 ? 'producto' : 'productos'}</span>
      <strong>{formatCop(total)}</strong>
    </div>

    <div class="drawer-actions">
      <a class="button primary block" href={session.user ? '#/checkout' : '#/login?next=/checkout'} onclick={closeDrawer}>Finalizar compra</a>
      <a class="button block" href="#/cart" onclick={closeDrawer}>Ver carrito</a>
      <button class="link" onclick={closeDrawer}>Seguir mirando</button>
    </div>

    <p class="hint"><Icon name="signalOff" size={16} /> Tu carrito queda guardado en este dispositivo, aunque te quedes sin señal.</p>
  </div>
{/if}
