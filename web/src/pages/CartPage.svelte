<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import ProductCard from '../lib/ProductCard.svelte'
  import ProductImage from '../lib/ProductImage.svelte'
  import { estimatedTotal, itemCount } from '../lib/cart'
  import { formatCop } from '../lib/money'
  import { cart, catalog, connection, findVariant, session, setCartQuantity } from '../lib/state.svelte'

  const count = $derived(itemCount(cart.lines))
  const total = $derived(estimatedTotal(cart.lines))
  const checkoutHref = $derived(session.user ? '#/checkout' : '#/login?next=/checkout')

  // Small, in-stock things the customer doesn't have yet, cheapest first: easy to add on top.
  const suggestions = $derived(
    (catalog.data?.products ?? [])
      .filter((p) => p.variants.some((v) => v.inStock) && !p.variants.some((v) => cart.lines.some((l) => l.variantId === v.id)))
      .sort((a, b) => Math.min(...a.variants.map((v) => v.unitPriceCents)) - Math.min(...b.variants.map((v) => v.unitPriceCents)))
      .slice(0, 4),
  )
</script>

<header class="rubric page-rubric"><span>Tu carrito</span><span>{count > 0 ? `${count} ${count === 1 ? 'producto' : 'productos'}` : ''}</span></header>
<h1 class="headline">Lo que <em>llevas</em></h1>

{#if cart.lines.length === 0}
  <section class="empty-state">
    <div class="empty-art" aria-hidden="true"><Icon name="bag" size={34} /></div>
    <h2>Tu carrito está vacío</h2>
    <p class="muted">Lo que agregues se queda guardado en este celular, aunque cierres la app o te quedes sin señal.</p>
    <a class="button primary" href="#/">Explorar la tienda</a>
  </section>
{:else}
  <div class="two-col">
    <ul class="line-list">
      {#each cart.lines as line (line.variantId)}
        {@const item = findVariant(line.variantId)}
        <li class="line">
          <ProductImage name={item?.product.name ?? 'producto'} url={item?.product.imageUrl} size="thumb" />
          <div class="line-info">
            <a class="line-name" href={item ? `#/p/${item.product.slug}` : '#/cart'}>{item?.product.name ?? 'Producto no disponible'}</a>
            {#if item && item.product.variants.length > 1}<span class="muted small">{item.variant.name}</span>{/if}
            <span class="muted small">{formatCop(line.knownUnitPriceCents)} c/u</span>
          </div>
          <div class="line-side">
            <strong>{formatCop(line.knownUnitPriceCents * line.quantity)}</strong>
            <div class="stepper" role="group" aria-label="Cantidad">
              <button onclick={() => setCartQuantity(line.variantId, line.quantity - 1)} aria-label={line.quantity === 1 ? 'Quitar' : 'Menos'}>
                <Icon name={line.quantity === 1 ? 'trash' : 'minus'} size={16} />
              </button>
              <span>{line.quantity}</span>
              <button onclick={() => setCartQuantity(line.variantId, line.quantity + 1)} aria-label="Más"><Icon name="plus" size={16} /></button>
            </div>
          </div>
        </li>
      {/each}
    </ul>

    <aside class="summary-card">
      <h2>Resumen</h2>
      <p class="row"><span>Total estimado</span><strong class="big">{formatCop(total)}</strong></p>
      <p class="hint"><Icon name="lock" size={16} /> Antes de pagar confirmamos precios y disponibilidad con la tienda.</p>

      {#if !connection.online}
        <p class="notice warn"><Icon name="signalOff" size={18} /> Necesitas señal para finalizar. Tu carrito queda guardado.</p>
      {:else}
        <a class="button primary block" href={checkoutHref}>
          {session.user ? 'Continuar' : 'Entrar y continuar'}
        </a>
      {/if}
      <a class="button ghost block" href="#/">Seguir comprando</a>
    </aside>
  </div>

  {#if connection.online}
    <div class="sticky-buy">
      <div>
        <strong>{formatCop(total)}</strong>
        <span class="muted small">total estimado</span>
      </div>
      <a class="button primary" href={checkoutHref}>Continuar</a>
    </div>
  {/if}
{/if}

{#if suggestions.length > 0}
  <section class="section">
    <header class="rubric"><span>{cart.lines.length === 0 ? 'Para empezar' : 'Completa tu pedido'}</span><span></span></header>
    <h2 class="headline">{cart.lines.length === 0 ? 'Algunas ideas' : 'Ya que vas a pedir…'}</h2>
    <ul class="grid">
      {#each suggestions as p (p.id)}<li><ProductCard product={p} /></li>{/each}
    </ul>
  </section>
{/if}
