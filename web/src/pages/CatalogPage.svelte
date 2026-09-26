<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import ProductCard from '../lib/ProductCard.svelte'
  import Stamp from '../lib/Stamp.svelte'
  import WovenBand from '../lib/WovenBand.svelte'
  import { categoryOrder, crafts } from '../lib/crafts'
  import { catalog, loadCatalog } from '../lib/state.svelte'
  import type { Product } from '../lib/types'

  type Sort = 'featured' | 'priceAsc' | 'priceDesc'

  let category = $state<string | null>(null)
  let search = $state('')
  let sort = $state<Sort>('featured')
  let shop: HTMLElement | undefined = $state()
  let how: HTMLElement | undefined = $state()

  const categories = $derived(
    [...(catalog.data?.categories ?? [])].sort((a, b) => rank(a.slug) - rank(b.slug)),
  )
  const categoryName = $derived(new Map(categories.map((c) => [c.id, c.name])))
  const categoryRank = $derived(new Map(categories.map((c, i) => [c.id, i])))

  // Categories that actually have products, each shown with its first product's photo.
  const categoryTiles = $derived(
    categories
      .map((c) => {
        const inCategory = catalog.data!.products.filter((p) => p.categoryId === c.id && p.imageUrl)
        const cover = inCategory.find((p) => p.slug === crafts[c.slug]?.featured) ?? inCategory[0]
        return { ...c, cover: cover?.imageUrl }
      })
      .filter((c) => catalog.data!.products.some((p) => p.categoryId === c.id)),
  )

  // Three crafts told as a story on the home page, each with its category's photo.
  const stories = $derived(
    categoryTiles
      .filter((c) => crafts[c.slug] && c.cover)
      .slice(0, 3)
      .map((c) => ({ ...c, craft: crafts[c.slug] })),
  )

  const products = $derived.by(() => {
    const term = normalize(search)
    const found = (catalog.data?.products ?? []).filter(
      (p) => (category === null || p.categoryId === category) && (term === '' || normalize(`${p.name} ${p.description}`).includes(term)),
    )
    return found.sort(compare)
  })

  const featuredSlugs = new Set(Object.values(crafts).map((c) => c.featured))

  function rank(slug: string) {
    const i = categoryOrder.indexOf(slug)
    return i === -1 ? categoryOrder.length : i
  }

  function fromPrice(p: Product) {
    return Math.min(...p.variants.map((v) => v.unitPriceCents))
  }

  // Featured: by category order, in-stock items before sold-out ones.
  function compare(a: Product, b: Product) {
    if (sort === 'priceAsc') return fromPrice(a) - fromPrice(b)
    if (sort === 'priceDesc') return fromPrice(b) - fromPrice(a)
    const soldOut = (p: Product) => (p.variants.some((v) => v.inStock) ? 0 : 1)
    const featured = (p: Product) => (featuredSlugs.has(p.slug) ? 0 : 1)
    return (
      soldOut(a) - soldOut(b) ||
      (categoryRank.get(a.categoryId) ?? 0) - (categoryRank.get(b.categoryId) ?? 0) ||
      featured(a) - featured(b)
    )
  }

  // "sombrero" finds "Sombrero" and "artesania" finds "Artesanía".
  function normalize(text: string) {
    return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim()
  }

  function pick(id: string | null) {
    category = id
    shop?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }
</script>

<section class="hero bleed">
  <img class="hero-photo" src="/img/hero-sierra.webp" alt="" fetchpriority="high" />
  <div class="hero-shade"></div>
  <div class="hero-content">
    <p class="eyebrow light">Tienda de artesanías colombianas</p>
    <h1>Lo hecho a mano,<br /><em>hasta tu vereda.</em></h1>
    <p class="hero-lead">Sombreros, mochilas, hamacas y café de quienes los hacen. La tienda funciona aunque la señal no llegue.</p>
    <div class="hero-actions">
      <button class="button gold" onclick={() => pick(null)}>Ver la tienda <Icon name="arrow" size={18} /></button>
      <button class="button outline-light" onclick={() => how?.scrollIntoView({ behavior: 'smooth' })}>Cómo funciona</button>
    </div>
  </div>
  <div class="hero-stamp"><Stamp /></div>
</section>

<div class="ticker bleed" aria-hidden="true">
  <div class="ticker-track">
    {#each Array(2) as _, i (i)}
      <span>Funciona sin señal</span><span>✦</span>
      <span>Precio confirmado antes de pagar</span><span>✦</span>
      <span>Hecho a mano en Colombia</span><span>✦</span>
      <span>Tu carrito se guarda en el celular</span><span>✦</span>
    {/each}
  </div>
</div>

{#if categoryTiles.length > 0}
  <section class="section">
    <div class="section-title">
      <p class="eyebrow">Explora</p>
      <h2>Por categoría</h2>
    </div>
    <ul class="category-tiles">
      {#each categoryTiles as c (c.id)}
        <li>
          <button class="category-tile" onclick={() => pick(c.id)} aria-pressed={category === c.id}>
            <span class="arch">
              {#if c.cover}<img src={c.cover} alt="" loading="lazy" />{/if}
            </span>
            <span class="category-name">{c.name}</span>
          </button>
        </li>
      {/each}
    </ul>
  </section>
{/if}

<section class="section" bind:this={shop}>
  {#if catalog.failed}
    <div class="empty-state">
      <Icon name="cloud" size={40} />
      <h2>No pudimos cargar el catálogo</h2>
      <p class="muted">Revisa tu conexión. Después de abrirlo una vez con señal, queda disponible aunque no la tengas.</p>
      <button class="button primary" onclick={() => loadCatalog()}>Intentar de nuevo</button>
    </div>
  {:else if !catalog.data}
    <ul class="grid" aria-busy="true">
      {#each Array(8) as _, i (i)}<li class="skeleton card-skeleton"></li>{/each}
    </ul>
  {:else}
    <div class="shop-head">
      <div class="section-title">
        <p class="eyebrow">La tienda</p>
        <h2>{category ? categoryName.get(category) : 'Todo lo que tenemos'}</h2>
      </div>
      <label class="search">
        <Icon name="search" size={18} />
        <input type="search" placeholder="Buscar sombreros, café…" bind:value={search} aria-label="Buscar productos" />
      </label>
    </div>

    <div class="filter-row">
      <div class="chips" role="group" aria-label="Categorías">
        <button class="chip" aria-pressed={category === null} onclick={() => (category = null)}>Todo</button>
        {#each categoryTiles as c (c.id)}
          <button class="chip" aria-pressed={category === c.id} onclick={() => (category = c.id)}>{c.name}</button>
        {/each}
      </div>
      <label class="sort">
        <span class="muted small">Ordenar</span>
        <select bind:value={sort}>
          <option value="featured">Destacados</option>
          <option value="priceAsc">Menor precio</option>
          <option value="priceDesc">Mayor precio</option>
        </select>
      </label>
    </div>

    {#if products.length === 0}
      <div class="empty-state">
        <Icon name="search" size={36} />
        <p>No encontramos nada con “{search}”.</p>
        <button class="button" onclick={() => (search = '')}>Ver todo</button>
      </div>
    {:else}
      <ul class="grid">
        {#each products as p (p.id)}
          <li><ProductCard product={p} category={categoryName.get(p.categoryId)} /></li>
        {/each}
      </ul>
    {/if}
  {/if}
</section>

{#if stories.length > 0}
  <section class="section stories">
    <div class="section-title center-title">
      <p class="eyebrow">El oficio</p>
      <h2>Cada pieza tiene de dónde venir</h2>
    </div>
    {#each stories as s, i (s.id)}
      <article class="story" class:flip={i % 2 === 1}>
        <div class="story-photo"><img src={s.cover} alt="" loading="lazy" /></div>
        <div class="story-text">
          <p class="eyebrow">{s.craft.region} · {s.craft.material}</p>
          <h3>{s.craft.title}</h3>
          <p>{s.craft.story}</p>
          <button class="link arrow-link" onclick={() => pick(s.id)}>Ver {s.name.toLowerCase()} <Icon name="arrow" size={18} /></button>
        </div>
      </article>
    {/each}
  </section>
{/if}

<section class="how bleed" bind:this={how}>
  <WovenBand />
  <div class="how-inner">
    <div class="section-title">
      <p class="eyebrow">Cómo funciona</p>
      <h2>Pensada para donde la señal va y viene</h2>
    </div>
    <ol class="how-steps">
      <li>
        <span class="how-num">1</span>
        <h3>Elige sin señal</h3>
        <p>El catálogo queda guardado en tu celular. Arma tu carrito en la finca, en el bus o donde sea.</p>
      </li>
      <li>
        <span class="how-num">2</span>
        <h3>Confirmamos antes de cobrar</h3>
        <p>Cuando vuelvas a tener señal revisamos precios y disponibilidad. Si algo cambió, te lo mostramos primero.</p>
      </li>
      <li>
        <span class="how-num">3</span>
        <h3>Llega hasta tu vereda</h3>
        <p>Nos dices cómo llegar, con indicaciones y todo, y el pedido sale hacia allá.</p>
      </li>
    </ol>
  </div>
</section>
