<script lang="ts">
  import ProductImage from '../lib/ProductImage.svelte'
  import { estimatedTotal } from '../lib/cart'
  import { formatCop } from '../lib/money'
  import { cart, connection, findVariant, session, setCartQuantity } from '../lib/state.svelte'
</script>

<h1>Tu carrito</h1>

{#if cart.lines.length === 0}
  <section class="empty">
    <p>Tu carrito está vacío.</p>
    <a class="button" href="#/">Ver productos</a>
  </section>
{:else}
  <ul class="cart-lines">
    {#each cart.lines as line (line.variantId)}
      {@const item = findVariant(line.variantId)}
      <li class="cart-line">
        <ProductImage name={item?.product.name ?? '?'} url={item?.product.imageUrl} size="thumb" />
        <div class="grow">
          <p class="line-name">{item ? `${item.product.name} · ${item.variant.name}` : 'Producto no disponible'}</p>
          <p class="muted">{formatCop(line.knownUnitPriceCents)} c/u</p>
        </div>
        <div class="stepper" role="group" aria-label="Cantidad">
          <button onclick={() => setCartQuantity(line.variantId, line.quantity - 1)} aria-label="Quitar uno">−</button>
          <span>{line.quantity}</span>
          <button onclick={() => setCartQuantity(line.variantId, line.quantity + 1)} aria-label="Agregar uno">+</button>
        </div>
      </li>
    {/each}
  </ul>

  <div class="summary">
    <p class="total"><span>Total estimado</span> <strong>{formatCop(estimatedTotal(cart.lines))}</strong></p>
    <p class="muted small">El total final se confirma con precios y disponibilidad actuales antes de pagar.</p>

    {#if !connection.online}
      <p class="notice warn">Necesitas conexión para finalizar la compra. Tu carrito queda guardado en este dispositivo.</p>
    {:else if session.user}
      <a class="button primary" href="#/checkout">Revisar y pagar</a>
    {:else}
      <a class="button primary" href="#/login?next=/checkout">Entrar para finalizar</a>
    {/if}
  </div>
{/if}
