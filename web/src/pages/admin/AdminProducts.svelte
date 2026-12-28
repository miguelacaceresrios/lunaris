<script lang="ts">
  import ProductImage from '../../lib/ProductImage.svelte'
  import type { AdminCatalog, AdminProduct } from '../../lib/adminTypes'
  import { describeError, request } from '../../lib/api'

  let data = $state<AdminCatalog | null>(null)
  let error = $state<string | null>(null)
  let search = $state('')

  $effect(() => {
    request<AdminCatalog>('/api/admin/catalog')
      .then((d) => (data = d))
      .catch((e) => (error = describeError(e)))
  })

  const categoryName = $derived(new Map(data?.categories.map((c) => [c.id, c.name])))
  const shown = $derived.by(() => {
    const text = search.trim().toLowerCase()
    return (data?.products ?? []).filter(
      (p) => p.name.toLowerCase().includes(text) || p.variants.some((v) => v.sku.toLowerCase().includes(text)),
    )
  })

  function stockText(p: AdminProduct) {
    const active = p.variants.filter((v) => v.isActive)
    if (active.length === 0) return 'Sin presentaciones a la venta'
    const available = active.reduce((sum, v) => sum + v.onHand - v.reserved, 0)
    const soldOut = active.filter((v) => v.onHand <= v.reserved).length
    if (available === 0) return 'Agotado'
    return `${available} disponibles${soldOut > 0 ? `, ${soldOut === 1 ? '1 presentación agotada' : `${soldOut} presentaciones agotadas`}` : ''}`
  }
</script>

<div class="page-head">
  <h1>Productos</h1>
  <a class="button primary" href="#/admin/products/new">Nuevo producto</a>
</div>

{#if error}
  <p class="notice error" role="alert">{error}</p>
{:else if !data}
  <div class="skeleton-block" aria-busy="true"></div>
{:else}
  <label class="admin-search">Buscar por nombre o SKU <input type="search" bind:value={search} /></label>
  {#if shown.length === 0}
    <p class="admin-empty">{search ? 'Nada coincide con esa búsqueda.' : 'Todavía no hay productos.'}</p>
  {/if}
  <ul class="order-list">
    {#each shown as p (p.id)}
      <li>
        <a class="order-card" href="#/admin/products/{p.id}">
          <div class="admin-product">
            <ProductImage name={p.name} url={p.imageUrl} size="thumb" />
            <div>
              <p class="order-code">{p.name}</p>
              <p class="muted small">{categoryName.get(p.categoryId)} · {stockText(p)}</p>
            </div>
          </div>
          {#if !p.isActive}<span class="status">Oculto</span>{/if}
        </a>
      </li>
    {/each}
  </ul>
{/if}
