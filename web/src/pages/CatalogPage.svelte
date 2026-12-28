<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import ProductCard from '../lib/ProductCard.svelte'
  import { categoryOrder, stories as categoryStories } from '../lib/categories'
  import { catalog, loadCatalog } from '../lib/state.svelte'
  import type { Product } from '../lib/types'

  type Sort = 'featured' | 'priceAsc' | 'priceDesc'

  // Repeating heights for the pinboard grid.
  const shapes = ['portrait', 'square', 'tall', 'square', 'portrait', 'tall'] as const

  let category = $state<string | null>(null)
  let search = $state('')
  let sort = $state<Sort>('featured')
  let shop: HTMLElement | undefined = $state()
  let how: HTMLElement | undefined = $state()

  // Columns are filled round-robin (not with CSS columns) so the grid reads left to right,
  // keeps the "Destacados" order and every column gets its share.
  let columnCount = $state(2)
  $effect(() => {
    const wide = matchMedia('(min-width: 1100px)')
    const medium = matchMedia('(min-width: 820px)')
    const update = () => (columnCount = wide.matches ? 4 : medium.matches ? 3 : 2)
    update()
    wide.addEventListener('change', update)
    medium.addEventListener('change', update)
    return () => {
      wide.removeEventListener('change', update)
      medium.removeEventListener('change', update)
    }
  })

  const categories = $derived(
    [...(catalog.data?.categories ?? [])].sort((a, b) => rank(a.slug) - rank(b.slug)),
  )
  const categoryName = $derived(new Map(categories.map((c) => [c.id, c.name])))
  const categoryRank = $derived(new Map(categories.map((c, i) => [c.id, i])))

  // Categories that actually have products, each shown with its featured product's photo.
  const categoryTiles = $derived(
    categories
      .map((c) => {
        const inCategory = catalog.data!.products.filter((p) => p.categoryId === c.id && p.imageUrl)
        const cover = inCategory.find((p) => p.slug === categoryStories[c.slug]?.featured) ?? inCategory[0]
        const count = catalog.data!.products.filter((p) => p.categoryId === c.id).length
        return { ...c, cover: cover?.imageUrl, count, title: categoryStories[c.slug]?.title }
      })
      .filter((c) => catalog.data!.products.some((p) => p.categoryId === c.id)),
  )

  const featuredStories = $derived(
    categoryTiles
      .filter((c) => categoryStories[c.slug] && c.cover)
      .slice(0, 3)
      .map((c) => ({ ...c, story: categoryStories[c.slug] })),
  )

  const products = $derived.by(() => {
    const term = normalize(search)
    const found = (catalog.data?.products ?? []).filter(
      (p) => (category === null || p.categoryId === category) && (term === '' || normalize(`${p.name} ${p.description}`).includes(term)),
    )
    return found.sort(compare)
  })

  const columns = $derived(
    Array.from({ length: columnCount }, (_, c) =>
      products.map((p, i) => ({ p, i })).filter(({ i }) => i % columnCount === c),
    ),
  )

  const featuredSlugs = new Set(Object.values(categoryStories).map((c) => c.featured))

  function rank(slug: string) {
    const i = categoryOrder.indexOf(slug)
    return i === -1 ? categoryOrder.length : i
  }

  function fromPrice(p: Product) {
    return Math.min(...p.variants.map((v) => v.unitPriceCents))
  }

  // Featured: in-stock first, then by category order, with each category's star piece first.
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

<section class="cover">
  <p class="cover-line"><span>Lunaris</span><span>Objetos para la casa</span><span>Hecho en Colombia</span></p>

  <div class="cover-grid">
    <div class="cover-text">
      <h1>La casa, <em>con calma.</em></h1>
      <p class="dek">Cerámica, lino y jabones hechos en talleres pequeños de Colombia. Una tienda tranquila que funciona incluso cuando la señal no llega.</p>
      <div class="hero-actions">
        <button class="button primary" onclick={() => pick(null)}>Explorar la tienda</button>
        <button class="link-quiet" onclick={() => how?.scrollIntoView({ behavior: 'smooth' })}>Cómo funciona <Icon name="arrow" size={16} /></button>
      </div>
    </div>

    <figure class="cover-photo">
      <img src="/img/hero-sala.webp" alt="Una mata en una matera blanca sobre la mesa" fetchpriority="high" />
      <figcaption>Un rincón de la casa, sin prisa.</figcaption>
    </figure>

    <figure class="cover-inset">
      <img src="/img/jarra-ceramica.webp" alt="Jarra de cerámica blanca" />
      <figcaption><em>Jarra de cerámica</em>, torneada en Ráquira.</figcaption>
    </figure>
  </div>
</section>

{#if categoryTiles.length > 0}
  <section class="section">
    <header class="rubric"><span>En esta edición</span><span>I</span></header>
    <ol class="toc">
      {#each categoryTiles as c, i (c.id)}
        <li>
          <button class="toc-row" onclick={() => pick(c.id)} aria-pressed={category === c.id}>
            <span class="toc-num">{String(i + 1).padStart(2, '0')}</span>
            <span class="toc-name">{c.name}</span>
            {#if c.title}<span class="toc-title">{c.title}</span>{/if}
            <span class="toc-count">{c.count} {c.count === 1 ? 'pieza' : 'piezas'}</span>
            {#if c.cover}<img src={c.cover} alt="" loading="lazy" />{/if}
          </button>
        </li>
      {/each}
    </ol>
  </section>
{/if}

<section class="section" bind:this={shop}>
  {#if catalog.failed}
    <div class="empty-state">
      <Icon name="cloud" size={40} />
      <h2>No pudimos cargar la tienda</h2>
      <p class="muted">Revisa tu conexión. Después de abrirla una vez con señal, queda disponible aunque no la tengas.</p>
      <button class="button primary" onclick={() => loadCatalog()}>Intentar de nuevo</button>
    </div>
  {:else if !catalog.data}
    <div class="masonry" style="--cols: {columnCount}" aria-busy="true">
      {#each Array(columnCount) as _, c (c)}
        <div class="masonry-col">
          <div class="skeleton card-skeleton shape-{shapes[c % shapes.length]}"></div>
          <div class="skeleton card-skeleton shape-{shapes[(c + 3) % shapes.length]}"></div>
        </div>
      {/each}
    </div>
  {:else}
    <header class="rubric"><span>La tienda</span><span>II</span></header>
    <div class="shop-head">
      <h2 class="headline">{category ? categoryName.get(category) : 'Todo lo que tenemos'}</h2>
      <label class="search">
        <Icon name="search" size={18} />
        <input type="search" placeholder="Buscar" bind:value={search} aria-label="Buscar productos" />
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
      <div class="masonry" style="--cols: {columnCount}">
        {#each columns as column, c (c)}
          <div class="masonry-col">
            {#each column as { p, i } (p.id)}
              <ProductCard product={p} shape={shapes[(i + c) % shapes.length]} />
            {/each}
          </div>
        {/each}
      </div>
    {/if}
  {/if}
</section>

{#if featuredStories.length > 0}
  <section class="section">
    <header class="rubric"><span>El oficio</span><span>III</span></header>
    <h2 class="headline">Cada pieza tiene <em>de dónde venir</em></h2>
    <div class="stories">
      {#each featuredStories as c (c.id)}
        <article class="story">
          <figure class="story-photo">
            <img src={c.cover} alt="" loading="lazy" />
            <figcaption>{c.story.origin} · {c.story.material}</figcaption>
          </figure>
          <h3>{c.story.title}</h3>
          <p class="story-body">{c.story.story}</p>
          <button class="link-quiet" onclick={() => pick(c.id)}>Ver {c.name.toLowerCase()} <Icon name="arrow" size={16} /></button>
        </article>
      {/each}
    </div>
  </section>
{/if}

<section class="section how" bind:this={how}>
  <header class="rubric"><span>Cómo funciona</span><span>IV</span></header>
  <div class="how-spread">
    <p class="how-quote">Pensada para donde <em>la señal va y viene.</em></p>
    <ol class="how-steps">
      <li><strong>Elige sin señal.</strong> La tienda queda guardada en tu celular. Arma tu carrito donde estés, con señal o sin ella.</li>
      <li><strong>Confirmamos antes de cobrar.</strong> Al volver la señal revisamos precios y disponibilidad. Si algo cambió, te lo mostramos primero.</li>
      <li><strong>Llega hasta tu vereda.</strong> Nos cuentas cómo llegar, con indicaciones y todo, y el pedido sale hacia allá.</li>
    </ol>
  </div>
</section>
