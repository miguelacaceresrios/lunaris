<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import ProductCard from '../lib/ProductCard.svelte'
  import ProductImage from '../lib/ProductImage.svelte'
  import { MAX_QUANTITY } from '../lib/cart'
  import { stories as categoryStories } from '../lib/categories'
  import { addAndShow } from '../lib/drawer.svelte'
  import { formatCop } from '../lib/money'
  import { catalog } from '../lib/state.svelte'

  let { slug }: { slug: string } = $props()

  const product = $derived(catalog.data?.products.find((p) => p.slug === slug))
  const category = $derived(catalog.data?.categories.find((c) => c.id === product?.categoryId))
  const story = $derived(category ? categoryStories[category.slug] : undefined)
  // Same category first, then the rest, so there's always something to suggest.
  const related = $derived.by(() => {
    const others = (catalog.data?.products ?? []).filter((p) => p.id !== product?.id)
    return [...others.filter((p) => p.categoryId === product?.categoryId), ...others.filter((p) => p.categoryId !== product?.categoryId)].slice(0, 4)
  })

  let selectedId = $state<string | null>(null)
  let quantity = $state(1)
  let zoom: HTMLDialogElement | undefined = $state()

  const selected = $derived(
    product?.variants.find((v) => v.id === selectedId) ?? product?.variants.find((v) => v.inStock) ?? product?.variants[0],
  )

  // Opening another product (from "También te puede gustar") resets the choices.
  $effect(() => {
    void slug
    selectedId = null
    quantity = 1
  })

  function add() {
    if (!selected?.inStock) return
    addAndShow(selected.id, selected.unitPriceCents, quantity)
    quantity = 1
  }
</script>

{#if !catalog.data}
  <div class="skeleton-block" aria-busy="true"></div>
{:else if !product}
  <section class="empty-state">
    <h1>Este producto ya no está disponible</h1>
    <a class="button primary" href="#/">Volver a la tienda</a>
  </section>
{:else}
  <nav class="crumbs" aria-label="Ruta">
    <a href="#/">Tienda</a>
    {#if category}<span>/</span><span>{category.name}</span>{/if}
  </nav>

  <article class="product">
    <div class="product-media">
      {#if product.imageUrl}
        <button class="zoomable" onclick={() => zoom?.showModal()} aria-label="Ver foto en grande">
          <ProductImage name={product.name} url={product.imageUrl} size="large" />
          <span class="zoom-hint"><Icon name="search" size={16} /> Ampliar</span>
        </button>
      {:else}
        <ProductImage name={product.name} size="large" />
      {/if}
    </div>

    <div class="product-info">
      {#if category}<p class="eyebrow">{category.name}{story ? ` · ${story.origin}` : ''}</p>{/if}
      <h1>{product.name}</h1>
      {#if product.description}<p class="lead">{product.description}</p>{/if}

      {#if selected}
        <div class="price-block">
          <strong>{formatCop(selected.unitPriceCents)}</strong>
          {#if selected.discountPercent > 0}
            <s>{formatCop(selected.priceCents)}</s>
            <span class="badge sale">Ahorras {formatCop(selected.priceCents - selected.unitPriceCents)}</span>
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
        {#if selected.lowStock}
          <p class="stock-note low"><span class="pulse" aria-hidden="true"></span> Quedan muy pocas unidades</p>
        {:else}
          <p class="stock-note"><span class="dot" aria-hidden="true"></span> Disponible</p>
        {/if}
        <div class="buy-row">
          <div class="stepper large" role="group" aria-label="Cantidad">
            <button onclick={() => (quantity = Math.max(1, quantity - 1))} aria-label="Menos"><Icon name="minus" size={18} /></button>
            <span aria-live="polite">{quantity}</span>
            <button onclick={() => (quantity = Math.min(MAX_QUANTITY, quantity + 1))} aria-label="Más"><Icon name="plus" size={18} /></button>
          </div>
          <button class="button primary grow" onclick={add}><Icon name="bag" size={20} /> Agregar al carrito</button>
        </div>
      {:else}
        <p class="notice">Esta opción está agotada por ahora. Mira las otras opciones o productos parecidos abajo.</p>
      {/if}

      <ul class="assurances">
        <li><Icon name="lock" size={18} /> <span><strong>Precio confirmado</strong> antes de cobrarte, siempre.</span></li>
        <li><Icon name="signalOff" size={18} /> <span><strong>Sin señal no pasa nada:</strong> tu carrito se queda guardado.</span></li>
        <li><Icon name="truck" size={18} /> <span><strong>Llega hasta donde estés:</strong> nos cuentas cómo llegar.</span></li>
      </ul>

      {#if story}
        <div class="details">
          <details open>
            <summary>El oficio <Icon name="plus" size={18} /></summary>
            <div class="craft-facts">
              <span><small>Origen</small>{story.origin}</span>
              <span><small>Material</small>{story.material}</span>
            </div>
            <p>{story.story}</p>
          </details>
          <details>
            <summary>Cuidados <Icon name="plus" size={18} /></summary>
            <p>{story.care}</p>
          </details>
          <details>
            <summary>Envío <Icon name="plus" size={18} /></summary>
            <p>Enviamos a todo el país. Si vives en zona rural, en el pedido nos cuentas la vereda, la finca o un punto de referencia para llegar.</p>
          </details>
        </div>
      {/if}
    </div>
  </article>

  {#if story}
    <section class="craft-quote">
      <p class="eyebrow">{story.origin}</p>
      <blockquote>{story.title}</blockquote>
    </section>
  {/if}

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
        <span class="muted small">{quantity} × {product.variants.length > 1 ? selected.name : product.name}</span>
      </div>
      <button class="button primary" onclick={add}><Icon name="bag" size={20} /> Agregar</button>
    </div>
  {/if}

  {#if product.imageUrl}
    <dialog class="zoom" bind:this={zoom} onclick={() => zoom?.close()}>
      <img src={product.imageUrl} alt={product.name} />
      <button class="icon-button light" aria-label="Cerrar"><Icon name="close" /></button>
    </dialog>
  {/if}
{/if}
