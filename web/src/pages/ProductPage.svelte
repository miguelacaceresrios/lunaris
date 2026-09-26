<script lang="ts">
  import ProductImage from '../lib/ProductImage.svelte'
  import { formatCop } from '../lib/money'
  import { addToCart, catalog } from '../lib/state.svelte'

  let { slug }: { slug: string } = $props()

  const product = $derived(catalog.data?.products.find((p) => p.slug === slug))
  let selectedId = $state<string | null>(null)
  let added = $state(false)

  const selected = $derived(
    product?.variants.find((v) => v.id === selectedId) ?? product?.variants.find((v) => v.inStock) ?? product?.variants[0],
  )

  function add() {
    if (!selected) return
    addToCart(selected.id, selected.unitPriceCents)
    added = true
  }
</script>

{#if !catalog.data}
  <p class="loading">Cargando…</p>
{:else if !product}
  <section class="empty">
    <h1>Este producto ya no está disponible</h1>
    <a class="button" href="#/">Ver el catálogo</a>
  </section>
{:else}
  <article class="product">
    <ProductImage name={product.name} url={product.imageUrl} size="large" />
    <div class="product-info">
      <a class="back" href="#/">← Catálogo</a>
      <h1>{product.name}</h1>
      {#if product.description}<p class="muted">{product.description}</p>{/if}

      {#if product.variants.length > 1}
        <fieldset class="variants">
          <legend>Elige una opción</legend>
          {#each product.variants as v (v.id)}
            <label class="variant" class:disabled={!v.inStock}>
              <input
                type="radio"
                name="variant"
                value={v.id}
                checked={selected?.id === v.id}
                disabled={!v.inStock}
                onchange={() => {
                  selectedId = v.id
                  added = false
                }}
              />
              <span>{v.name}</span>
              {#if !v.inStock}<small>Agotado</small>{/if}
            </label>
          {/each}
        </fieldset>
      {/if}

      {#if selected}
        <p class="price large">
          {formatCop(selected.unitPriceCents)}
          {#if selected.discountPercent > 0}
            <s class="muted">{formatCop(selected.priceCents)}</s>
            <span class="tag sale">-{selected.discountPercent}%</span>
          {/if}
        </p>

        {#if selected.inStock}
          <button class="button primary" onclick={add}>Agregar al carrito</button>
          {#if added}
            <p class="notice" role="status">Agregado. <a href="#/cart">Ver carrito</a></p>
          {/if}
        {:else}
          <p class="muted">Agotado por ahora.</p>
        {/if}
      {/if}
    </div>
  </article>
{/if}
