<script lang="ts">
  import ProductImage from '../lib/ProductImage.svelte'
  import { formatCop } from '../lib/money'
  import { catalog, loadCatalog } from '../lib/state.svelte'

  let category = $state<string | null>(null)
  let search = $state('')

  const products = $derived.by(() => {
    const term = normalize(search)
    return (catalog.data?.products ?? []).filter(
      (p) => (category === null || p.categoryId === category) && (term === '' || normalize(p.name).includes(term)),
    )
  })

  // "sombrero" should find "Sombrero" and "artesania" should find "Artesanía".
  function normalize(text: string) {
    return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim()
  }

  function fromPrice(unitPrices: number[]) {
    return Math.min(...unitPrices)
  }
</script>

{#if catalog.failed}
  <section class="empty">
    <h1>No pudimos cargar el catálogo</h1>
    <p>Revisa tu conexión. Cuando lo abras una vez con señal, quedará disponible sin conexión.</p>
    <button class="button" onclick={() => loadCatalog()}>Reintentar</button>
  </section>
{:else if !catalog.data}
  <p class="loading">Cargando catálogo…</p>
{:else}
  <div class="filters">
    <input type="search" placeholder="Buscar productos" bind:value={search} aria-label="Buscar productos" />
    <div class="chips" role="group" aria-label="Categorías">
      <button class="chip" aria-pressed={category === null} onclick={() => (category = null)}>Todo</button>
      {#each catalog.data.categories as c (c.id)}
        <button class="chip" aria-pressed={category === c.id} onclick={() => (category = c.id)}>{c.name}</button>
      {/each}
    </div>
  </div>

  {#if products.length === 0}
    <p class="empty">No encontramos productos con esa búsqueda.</p>
  {:else}
    <ul class="grid">
      {#each products as p (p.id)}
        {@const inStock = p.variants.some((v) => v.inStock)}
        {@const maxDiscount = Math.max(...p.variants.map((v) => v.discountPercent))}
        <li>
          <a class="card" href="#/p/{p.slug}">
            <ProductImage name={p.name} url={p.imageUrl} />
            {#if maxDiscount > 0}<span class="tag sale">-{maxDiscount}%</span>{/if}
            <div class="card-body">
              <h2>{p.name}</h2>
              <p class="price">
                {p.variants.length > 1 ? 'Desde ' : ''}{formatCop(fromPrice(p.variants.map((v) => v.unitPriceCents)))}
              </p>
              {#if !inStock}<p class="muted">Agotado</p>{/if}
            </div>
          </a>
        </li>
      {/each}
    </ul>
  {/if}
{/if}
