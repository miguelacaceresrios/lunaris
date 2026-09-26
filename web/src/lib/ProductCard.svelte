<script lang="ts">
  import Icon from './Icon.svelte'
  import ProductImage from './ProductImage.svelte'
  import { addAndShow } from './drawer.svelte'
  import { formatCop } from './money'
  import type { Product } from './types'

  // shape varies the photo height so the masonry grid looks like a pinboard.
  let { product, shape = 'portrait' }: { product: Product; shape?: 'portrait' | 'square' | 'tall' } = $props()

  const inStock = $derived(product.variants.some((v) => v.inStock))
  const lowStock = $derived(inStock && product.variants.filter((v) => v.inStock).every((v) => v.lowStock))
  const cheapest = $derived(product.variants.reduce((a, b) => (b.unitPriceCents < a.unitPriceCents ? b : a)))
  const maxDiscount = $derived(Math.max(...product.variants.map((v) => v.discountPercent)))
  // Quick add only makes sense when there's nothing to choose.
  const quickAdd = $derived(product.variants.length === 1 && product.variants[0].inStock ? product.variants[0] : null)

  function add(event: MouseEvent) {
    event.preventDefault()
    if (quickAdd) addAndShow(quickAdd.id, quickAdd.unitPriceCents)
  }
</script>

<a class="card shape-{shape}" class:sold-out={!inStock} href="#/p/{product.slug}">
  <div class="card-media">
    <ProductImage name={product.name} url={product.imageUrl} />
    <div class="card-badges">
      {#if !inStock}
        <span class="badge">Agotado</span>
      {:else}
        {#if maxDiscount > 0}<span class="badge">−{maxDiscount}%</span>{/if}
        {#if lowStock}<span class="badge">Últimas unidades</span>{/if}
      {/if}
    </div>
    {#if quickAdd}
      <button class="quick-add" onclick={add} aria-label="Agregar {product.name} al carrito">
        <Icon name="plus" size={16} /><span>Agregar</span>
      </button>
    {/if}
  </div>
  <div class="card-body">
    <h3>{product.name}</h3>
    <p class="card-price">
      {#if product.variants.length > 1}<span class="muted">desde</span>{/if}
      {formatCop(cheapest.unitPriceCents)}
      {#if cheapest.discountPercent > 0}<s>{formatCop(cheapest.priceCents)}</s>{/if}
    </p>
  </div>
</a>
