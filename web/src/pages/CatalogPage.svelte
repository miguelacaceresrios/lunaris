<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import ProductImage from '../lib/ProductImage.svelte'
  import { formatCop } from '../lib/money'
  import { catalog, loadCatalog } from '../lib/state.svelte'

  let category = $state<string | null>(null)
  let search = $state('')

  const categoryName = $derived(new Map((catalog.data?.categories ?? []).map((c) => [c.id, c.name])))

  const products = $derived.by(() => {
    const term = normalize(search)
    return (catalog.data?.products ?? []).filter(
      (p) => (category === null || p.categoryId === category) && (term === '' || normalize(`${p.name} ${p.description}`).includes(term)),
    )
  })

  // "sombrero" finds "Sombrero" and "artesania" finds "Artesanía".
  function normalize(text: string) {
    return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim()
  }
</script>

<section class="hero">
  <div class="hero-text">
    <p class="eyebrow">Artesanías y básicos · Hecho en Colombia</p>
    <h1>Lo hecho a mano, <em>hasta tu vereda.</em></h1>
    <p class="lead">Mira el catálogo aunque no tengas señal. Tu carrito se guarda en el celular y te avisamos si algo cambió antes de pagar.</p>
    <ul class="promises">
      <li><Icon name="signalOff" size={18} /> Funciona sin señal</li>
      <li><Icon name="lock" size={18} /> Precio confirmado antes de pagar</li>
      <li><Icon name="truck" size={18} /> Envíos a todo el país</li>
    </ul>
  </div>
  <div class="hero-art" aria-hidden="true">
    <ProductImage name="Mochila wayuu hero" size="large" />
    <ProductImage name="Vueltiao" size="large" />
  </div>
</section>

{#if catalog.failed}
  <section class="empty-state">
    <Icon name="cloud" size={40} />
    <h2>No pudimos cargar el catálogo</h2>
    <p class="muted">Revisa tu conexión. Después de abrirlo una vez con señal, queda disponible aunque no la tengas.</p>
    <button class="button primary" onclick={() => loadCatalog()}>Intentar de nuevo</button>
  </section>
{:else if !catalog.data}
  <ul class="grid" aria-busy="true">
    {#each Array(6) as _, i (i)}<li class="card skeleton"></li>{/each}
  </ul>
{:else}
  <div class="toolbar">
    <label class="search">
      <Icon name="search" size={18} />
      <input type="search" placeholder="¿Qué estás buscando?" bind:value={search} aria-label="Buscar productos" />
    </label>
    <div class="chips" role="group" aria-label="Categorías">
      <button class="chip" aria-pressed={category === null} onclick={() => (category = null)}>Todo</button>
      {#each catalog.data.categories as c (c.id)}
        <button class="chip" aria-pressed={category === c.id} onclick={() => (category = c.id)}>{c.name}</button>
      {/each}
    </div>
  </div>

  <div class="section-head">
    <h2>{category ? categoryName.get(category) : 'Todo el catálogo'}</h2>
    <span class="muted">{products.length} {products.length === 1 ? 'producto' : 'productos'}</span>
  </div>

  {#if products.length === 0}
    <section class="empty-state">
      <Icon name="search" size={36} />
      <p>No encontramos nada con “{search}”.</p>
      <button class="button" onclick={() => (search = '')}>Ver todo</button>
    </section>
  {:else}
    <ul class="grid">
      {#each products as p (p.id)}
        {@const inStock = p.variants.some((v) => v.inStock)}
        {@const cheapest = p.variants.reduce((a, b) => (b.unitPriceCents < a.unitPriceCents ? b : a))}
        {@const maxDiscount = Math.max(...p.variants.map((v) => v.discountPercent))}
        <li>
          <a class="card" class:sold-out={!inStock} href="#/p/{p.slug}">
            <div class="card-media">
              <ProductImage name={p.name} url={p.imageUrl} />
              {#if !inStock}
                <span class="badge dark">Agotado</span>
              {:else if maxDiscount > 0}
                <span class="badge sale">−{maxDiscount}%</span>
              {/if}
            </div>
            <div class="card-body">
              <p class="card-category">{categoryName.get(p.categoryId)}</p>
              <h3>{p.name}</h3>
              <p class="card-price">
                {#if p.variants.length > 1}<span class="from">desde</span>{/if}
                <strong>{formatCop(cheapest.unitPriceCents)}</strong>
                {#if cheapest.discountPercent > 0}<s>{formatCop(cheapest.priceCents)}</s>{/if}
              </p>
            </div>
          </a>
        </li>
      {/each}
    </ul>
  {/if}
{/if}
