<script lang="ts">
  import Icon from '../../lib/Icon.svelte'
  import type { AdminCatalog, AdminProduct } from '../../lib/adminTypes'
  import { describeError, request } from '../../lib/api'
  import { navigate } from '../../lib/router.svelte'
  import { loadCatalog } from '../../lib/state.svelte'
  import type { Category } from '../../lib/types'
  import VariantRow from './VariantRow.svelte'

  let { id }: { id: string | null } = $props()

  const NEW_CATEGORY = 'new'

  let categories = $state<Category[] | null>(null)
  let product = $state<AdminProduct | null>(null)
  let form = $state({ categoryId: '', name: '', description: '', imageUrl: '', isActive: true })
  let newCategory = $state('')
  let variant = $state({ sku: '', name: '', pesos: '', discountPercent: 0, stock: 0 })
  let error = $state<string | null>(null)
  let saved = $state(false)
  let busy = $state(false)

  $effect(() => {
    request<AdminCatalog>('/api/admin/catalog')
      .then((catalog) => {
        const found = catalog.products.find((p) => p.id === id)
        if (id && !found) {
          error = 'Ese producto no existe.'
          return
        }
        if (found) {
          const { categoryId, name, description, imageUrl = '', isActive } = found
          form = { categoryId, name, description, imageUrl, isActive }
          product = found
        } else {
          form.categoryId = catalog.categories[0]?.id ?? NEW_CATEGORY
        }
        categories = catalog.categories
      })
      .catch((e) => (error = describeError(e)))
  })

  async function run(action: () => Promise<void>) {
    busy = true
    error = null
    saved = false
    try {
      await action()
      saved = true
      void loadCatalog()
    } catch (e) {
      error = describeError(e)
    } finally {
      busy = false
    }
  }

  const save = (event: SubmitEvent) => {
    event.preventDefault()
    return run(async () => {
      if (form.categoryId === NEW_CATEGORY) {
        const created = await request<Category>('/api/admin/categories', { method: 'POST', body: { name: newCategory } })
        // Kept selected, so a failure below doesn't create the category twice on retry.
        categories = [...(categories ?? []), created]
        form.categoryId = created.id
        newCategory = ''
      }
      const body = { ...form, imageUrl: form.imageUrl.trim() || null }
      if (product) {
        product = await request<AdminProduct>(`/api/admin/products/${product.id}`, { method: 'PUT', body })
      } else {
        const created = await request<AdminProduct>('/api/admin/products', { method: 'POST', body })
        navigate(`/admin/products/${created.id}`)
      }
    })
  }

  const addVariant = (event: SubmitEvent) => {
    event.preventDefault()
    return run(async () => {
      const { sku, name, pesos, discountPercent, stock } = variant
      product = await request<AdminProduct>(`/api/admin/products/${product!.id}/variants`, {
        method: 'POST',
        body: { sku, name, priceCents: Number(pesos) * 100, discountPercent, stock },
      })
      variant = { sku: '', name: '', pesos: '', discountPercent: 0, stock: 0 }
    })
  }
</script>

<a class="back" href="#/admin/products"><Icon name="back" size={18} /> Productos</a>
<div class="page-head">
  <h1>{product?.name ?? 'Nuevo producto'}</h1>
  {#if product?.isActive}<a href="#/p/{product.slug}">Ver en la tienda</a>{/if}
</div>

<div class="admin-message" aria-live="polite">
  {#if error}<p class="notice error">{error}</p>{:else if saved}<p class="notice">Guardado.</p>{/if}
</div>

{#if categories}
  <form class="panel admin-form admin-block" onsubmit={save}>
    <label>Nombre <input required maxlength="200" bind:value={form.name} /></label>
    <label>Categoría
      <select bind:value={form.categoryId}>
        {#each categories as c (c.id)}<option value={c.id}>{c.name}</option>{/each}
        <option value={NEW_CATEGORY}>Crear una categoría…</option>
      </select>
    </label>
    {#if form.categoryId === NEW_CATEGORY}
      <label>Nombre de la categoría <input required maxlength="100" bind:value={newCategory} /></label>
    {/if}
    <label class="wide">Descripción <textarea rows="4" maxlength="4000" bind:value={form.description}></textarea></label>
    <label class="wide">Dirección de la foto
      <input maxlength="500" pattern="(/(?!/)|https://)\S+" title="Una ruta de la tienda (/img/foto.webp) o una dirección https" placeholder="/img/foto.webp" bind:value={form.imageUrl} />
    </label>
    <label class="check wide"><input type="checkbox" bind:checked={form.isActive} /> Visible en la tienda</label>
    <button class="button primary" disabled={busy}>{product ? 'Guardar' : 'Crear producto'}</button>
  </form>
{:else if !error}
  <div class="skeleton-block" aria-busy="true"></div>
{/if}

{#if product}
  <section class="admin-block">
    <h2>Presentaciones</h2>
    {#if product.variants.length === 0}
      <p class="muted">Agrega al menos una: sin presentaciones, el producto no aparece en la tienda.</p>
    {/if}
    {#each product.variants as v (v.id)}
      <VariantRow variant={v} {busy} {run} onchange={(p) => (product = p)} />
    {/each}

    <form class="panel admin-form admin-block" onsubmit={addVariant}>
      <h3 class="wide">Agregar presentación</h3>
      <label>SKU <input required maxlength="64" pattern="[A-Za-z0-9._\-]+" title="Letras, números, puntos y guiones" bind:value={variant.sku} /></label>
      <label>Nombre <input required maxlength="200" placeholder="1 litro" bind:value={variant.name} /></label>
      <label>Precio en pesos <input required type="number" min="1" max="1000000000" step="1" inputmode="numeric" bind:value={variant.pesos} /></label>
      <label>Descuento (%) <input required type="number" min="0" max="100" step="1" bind:value={variant.discountPercent} /></label>
      <label>Unidades <input required type="number" min="0" max="1000000" step="1" bind:value={variant.stock} /></label>
      <button class="button" disabled={busy}>Agregar</button>
    </form>
  </section>
{/if}
