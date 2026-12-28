<script lang="ts">
  import { untrack } from 'svelte'
  import Icon from '../lib/Icon.svelte'
  import ProductImage from '../lib/ProductImage.svelte'
  import { ApiError, describeError, request } from '../lib/api'
  import { acceptPriceChanges, resolveStockIssue } from '../lib/cart'
  import { formatCop } from '../lib/money'
  import { navigate } from '../lib/router.svelte'
  import { cart, clearCart, connection, findVariant, priceCart, session, updateCart } from '../lib/state.svelte'
  import { load, save } from '../lib/storage'
  import type { CartIssue, Order, PricedCart, ShippingAddress } from '../lib/types'

  const ADDRESS_KEY = 'lunaris.address.v1'
  const PENDING_KEY = 'lunaris.pendingCheckout.v1'

  let priced = $state<PricedCart | null>(null)
  let error = $state<string | null>(null)
  let busy = $state(false)
  let address = $state<ShippingAddress>(
    load(ADDRESS_KEY, { recipientName: '', phone: '', addressLine: '', city: '', department: '' }),
  )

  const priceChanges = $derived(priced?.issues.filter((i) => i.code === 'priceChanged') ?? [])
  const stockIssues = $derived(priced?.issues.filter((i) => i.code !== 'priceChanged') ?? [])
  const canPay = $derived(
    !!priced && priced.canCheckout && priceChanges.length === 0 && connection.online && !busy,
  )

  // Runs once the session is restored; cart changes made on this page call refresh() themselves.
  $effect(() => {
    if (!session.ready) return
    const loggedIn = session.user !== null
    untrack(() => {
      if (!loggedIn) navigate('/login?next=/checkout')
      else if (cart.lines.length === 0) navigate('/cart')
      else void refresh()
    })
  })

  async function refresh() {
    error = null
    try {
      priced = await priceCart()
    } catch (e) {
      error = describeError(e)
    }
  }

  function nameOf(issue: CartIssue) {
    const item = findVariant(issue.variantId)
    if (!item) return 'Un producto'
    return item.product.variants.length > 1 ? `${item.product.name} (${item.variant.name})` : item.product.name
  }

  function knownPrice(variantId: string) {
    return cart.lines.find((l) => l.variantId === variantId)?.knownUnitPriceCents ?? 0
  }

  async function acceptPrices() {
    updateCart((lines) => acceptPriceChanges(lines, priceChanges))
    await refresh()
  }

  async function fix(issue: CartIssue) {
    updateCart((lines) => resolveStockIssue(lines, issue))
    if (cart.lines.length === 0) navigate('/cart')
    else await refresh()
  }

  // Same cart + address + total => same key, so a retry after a timeout can't create a second order.
  function idempotencyKey(total: number) {
    const fingerprint = JSON.stringify([cart.lines.map((l) => [l.variantId, l.quantity]), address, total])
    const pending = load<{ key: string; fingerprint: string } | null>(PENDING_KEY, null)
    if (pending?.fingerprint === fingerprint) return pending.key
    const key = crypto.randomUUID()
    save(PENDING_KEY, { key, fingerprint })
    return key
  }

  async function placeOrder(event: SubmitEvent) {
    event.preventDefault()
    if (!priced || !canPay) return

    busy = true
    error = null
    save(ADDRESS_KEY, address)
    try {
      const order = await request<Order>('/api/checkout', {
        method: 'POST',
        headers: { 'Idempotency-Key': idempotencyKey(priced.totalCents) },
        body: { lines: cart.lines.map((l) => ({ variantId: l.variantId, quantity: l.quantity })), expectedTotalCents: priced.totalCents, shippingAddress: address },
      })
      save(PENDING_KEY, null)
      clearCart()
      navigate(`/orders/${order.id}?new=1`)
    } catch (e) {
      // Prices or stock changed while the customer was on this page: show the new cart.
      if (e instanceof ApiError && e.status === 409 && e.problem.cart) {
        priced = e.problem.cart as PricedCart
        error = 'Algo cambió en tu carrito. Revísalo antes de confirmar.'
      } else {
        error = describeError(e)
      }
    } finally {
      busy = false
    }
  }
</script>

<ol class="steps" aria-label="Pasos">
  <li class="done"><span>1</span> Carrito</li>
  <li class="current" aria-current="step"><span>2</span> Envío y confirmación</li>
  <li><span>3</span> Pago</li>
</ol>

<h1>Revisa tu pedido</h1>

{#if error}
  <p class="notice error" role="alert"><Icon name="alert" size={18} /> {error}</p>
{/if}

{#if !priced}
  {#if error}
    <button class="button" onclick={refresh}>Intentar de nuevo</button>
  {:else}
    <div class="checking"><span class="spinner" aria-hidden="true"></span> Confirmando precios y disponibilidad con la tienda…</div>
  {/if}
{:else}
  <div class="two-col">
    <div class="stack">
      {#if priceChanges.length > 0}
        <section class="issue-card">
          <header><Icon name="alert" /> <h2>Algunos precios cambiaron</h2></header>
          <p class="muted small">Mientras armabas tu carrito, la tienda actualizó estos precios. Revísalos antes de seguir.</p>
          <ul>
            {#each priceChanges as issue (issue.variantId)}
              {@const before = knownPrice(issue.variantId)}
              {@const after = issue.currentUnitPriceCents ?? 0}
              <li>
                <span>{nameOf(issue)}</span>
                <span class="price-change">
                  <s>{formatCop(before)}</s>
                  <Icon name="arrow" size={14} />
                  <strong class:up={after > before} class:down={after < before}>{formatCop(after)}</strong>
                </span>
              </li>
            {/each}
          </ul>
          <button class="button primary" onclick={acceptPrices}>Entendido, seguir con los precios nuevos</button>
        </section>
      {/if}

      {#if stockIssues.length > 0}
        <section class="issue-card">
          <header><Icon name="alert" /> <h2>Revisa la disponibilidad</h2></header>
          <ul>
            {#each stockIssues as issue (issue.variantId)}
              <li>
                <span>
                  {nameOf(issue)}
                  <span class="muted small">
                    {#if issue.code === 'insufficientStock'}· solo quedan {issue.available}{:else if issue.code === 'outOfStock'}· se agotó{:else}· ya no está disponible{/if}
                  </span>
                </span>
                <button class="button small" onclick={() => fix(issue)}>
                  {issue.code === 'insufficientStock' ? `Llevar ${issue.available}` : 'Quitar'}
                </button>
              </li>
            {/each}
          </ul>
        </section>
      {/if}

      <form id="checkout-form" class="panel address" onsubmit={placeOrder}>
        <header><Icon name="truck" /> <h2>¿A dónde lo enviamos?</h2></header>
        <label>Nombre de quien recibe
          <input required maxlength="120" autocomplete="name" bind:value={address.recipientName} />
        </label>
        <label>Celular
          <input required type="tel" inputmode="tel" pattern="\+?[0-9 ]{'{7,20}'}" autocomplete="tel" placeholder="300 123 4567" bind:value={address.phone} />
        </label>
        <label>Dirección o indicaciones
          <input required maxlength="200" placeholder="Vereda, finca, barrio o calle" bind:value={address.addressLine} />
          <small class="muted">En zona rural, cuéntanos cómo llegar: vereda, finca, punto de referencia.</small>
        </label>
        <div class="two">
          <label>Municipio <input required maxlength="80" bind:value={address.city} /></label>
          <label>Departamento <input required maxlength="80" bind:value={address.department} /></label>
        </div>
        <p class="muted small">Guardamos esta dirección en tu celular para la próxima compra.</p>
      </form>
    </div>

    <aside class="summary-card">
      <h2>Tu pedido</h2>
      <ul class="summary-lines">
        {#each priced.lines as line (line.variantId)}
          {@const item = findVariant(line.variantId)}
          <li>
            <ProductImage name={item?.product.name ?? line.name} url={item?.product.imageUrl} size="thumb" />
            <span class="grow">
              {item?.product.name ?? line.name}
              <span class="muted small">× {line.quantity}</span>
            </span>
            <span>{formatCop(line.lineTotalCents)}</span>
          </li>
        {/each}
      </ul>
      <div class="totals">
        <p class="row"><span>Subtotal</span><span>{formatCop(priced.subtotalCents)}</span></p>
        {#if priced.discountCents > 0}
          <p class="row savings"><span>Ahorras</span><span>−{formatCop(priced.discountCents)}</span></p>
        {/if}
        <p class="row total"><span>Total</span><strong>{formatCop(priced.totalCents)}</strong></p>
      </div>

      <button class="button primary block" type="submit" form="checkout-form" disabled={!canPay}>
        {#if busy}<span class="spinner" aria-hidden="true"></span> Confirmando…{:else}Confirmar pedido{/if}
      </button>
      {#if priceChanges.length > 0}
        <p class="muted small center">Acepta los precios nuevos para continuar.</p>
      {:else if !connection.online}
        <p class="muted small center">Necesitas señal para confirmar.</p>
      {/if}
      <p class="hint"><Icon name="lock" size={16} /> Al confirmar apartamos tus productos por unos minutos y pasas a pagar con Wompi. Nunca vemos los datos de tu tarjeta.</p>
    </aside>
  </div>
{/if}
