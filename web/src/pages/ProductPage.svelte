<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import ProductCard from '../lib/ProductCard.svelte'
  import ProductImage from '../lib/ProductImage.svelte'
  import { MAX_QUANTITY } from '../lib/cart'
  import { formatCop } from '../lib/money'
  import { addToCart, catalog } from '../lib/state.svelte'
  import { showToast } from '../lib/toast.svelte'

  let { slug }: { slug: string } = $props()

  const product = $derived(catalog.data?.products.find((p) => p.slug === slug))
  const category = $derived(catalog.data?.categories.find((c) => c.id === product?.categoryId))
  // Same category first, then the rest, so there's always something to suggest.
  const related = $derived.by(() => {
    const others = (catalog.data?.products ?? []).filter((p) => p.id !== product?.id)
    return [...others.filter((p) => p.categoryId === product?.categoryId), ...others.filter((p) => p.categoryId !== product?.categoryId)].slice(0, 4)
  })
  let selectedId = $state<string | null>(null)
  let quantity = $state(1)

  const selected = $derived(
    product?.variants.find((v) => v.id === selectedId) ?? product?.variants.find((v) => v.inStock) ?? product?.variants[0],
  )

  function add() {
    if (!selected || !product) return
    addToCart(selected.id, selected.unitPriceCents, quantity)
    showToast(`${product.name} en tu carrito`, { label: 'Ver carrito', href: '#/cart' })
    quantity = 1
  }
</script>

{#if !catalog.data}
  <div class="product skeleton-block" aria-busy="true"></div>
{:else if !product}
  <section class="empty-state">
    <h1>Este producto ya no está disponible</h1>
    <a class="button primary" href="#/">Volver a la tienda</a>
  </section>
{:else}
  <a class="back" href="#/"><Icon name="back" size={18} /> Tienda</a>

  <article class="product">
    <div class="product-media">
      <ProductImage name={product.name} url={product.imageUrl} size="large" />
    </div>

    <div class="product-info">
      {#if category}<p class="eyebrow">{category.name}</p>{/if}
      <h1>{product.name}</h1>
      {#if product.description}<p class="lead">{product.description}</p>{/if}

      {#if selected}
        <div class="price-block">
          <strong>{formatCop(selected.unitPriceCents)}</strong>
          {#if selected.discountPercent > 0}
            <s>{formatCop(selected.priceCents)}</s>
            <span class="badge sale">−{selected.discountPercent}%</span>
          {/if}
        </div>
      {/if}

      {#if product.variants.length > 1}
        <fieldset class="variants">
          <legend>Elige una opción</legend>
          <div class="variant-list">
            {#each product.variants as v (v.id)}
              <label class="variant" class:disabled={!v.inStock}>
                <input
                  type="radio"
                  name="variant"
                  value={v.id}
                  checked={selected?.id === v.id}
                  disabled={!v.inStock}
                  onchange={() => (selectedId = v.id)}
                />
                <span>{v.name}</span>
                {#if !v.inStock}<small>agotado</small>{/if}
              </label>
            {/each}
          </div>
        </fieldset>
      {/if}

      {#if selected?.inStock}
        <div class="buy-row">
          <div class="stepper large" role="group" aria-label="Cantidad">
            <button onclick={() => (quantity = Math.max(1, quantity - 1))} aria-label="Menos"><Icon name="minus" size={18} /></button>
            <span aria-live="polite">{quantity}</span>
            <button onclick={() => (quantity = Math.min(MAX_QUANTITY, quantity + 1))} aria-label="Más"><Icon name="plus" size={18} /></button>
          </div>
          <button class="button primary grow" onclick={add}><Icon name="bag" size={20} /> Agregar al carrito</button>
        </div>
      {:else}
        <p class="notice">Esta opción está agotada por ahora.</p>
      {/if}

      <ul class="assurances">
        <li><Icon name="lock" size={18} /> Confirmamos precio y disponibilidad antes de cobrarte.</li>
        <li><Icon name="signalOff" size={18} /> Tu carrito se guarda aunque pierdas la señal.</li>
        <li><Icon name="leaf" size={18} /> Hecho por artesanos y talleres locales.</li>
      </ul>
    </div>
  </article>

  {#if related.length > 0}
    <section class="section">
      <div class="section-title">
        <p class="eyebrow">Sigue mirando</p>
        <h2>También te puede gustar</h2>
      </div>
      <ul class="grid">
        {#each related as p (p.id)}<li><ProductCard product={p} /></li>{/each}
      </ul>
    </section>
  {/if}

  {#if selected?.inStock}
    <div class="sticky-buy">
      <div>
        <strong>{formatCop(selected.unitPriceCents * quantity)}</strong>
        <span class="muted small">{quantity} × {selected.name}</span>
      </div>
      <button class="button primary" onclick={add}><Icon name="bag" size={20} /> Agregar</button>
    </div>
  {/if}
{/if}
