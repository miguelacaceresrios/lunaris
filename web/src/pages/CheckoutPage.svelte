<script lang="ts">
  import { untrack } from 'svelte'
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
    return item ? `${item.product.name} · ${item.variant.name}` : 'Un producto'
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

<h1>Finalizar compra</h1>

{#if error}<p class="notice error" role="alert">{error}</p>{/if}

{#if !priced}
  {#if !error}<p class="loading">Confirmando precios y disponibilidad…</p>{/if}
  {#if error}<button class="button" onclick={refresh}>Reintentar</button>{/if}
{:else}
  {#if priceChanges.length > 0}
    <section class="notice warn">
      <h2>Algunos precios cambiaron</h2>
      <ul>
        {#each priceChanges as issue (issue.variantId)}
          <li>
            {nameOf(issue)}: <s>{formatCop(knownPrice(issue.variantId))}</s> → <strong>{formatCop(issue.currentUnitPriceCents ?? 0)}</strong>
          </li>
        {/each}
      </ul>
      <button class="button" onclick={acceptPrices}>Entendido, usar precios nuevos</button>
    </section>
  {/if}

  {#if stockIssues.length > 0}
    <section class="notice warn">
      <h2>Revisa la disponibilidad</h2>
      <ul>
        {#each stockIssues as issue (issue.variantId)}
          <li>
            {nameOf(issue)}:
            {#if issue.code === 'insufficientStock'}
              solo quedan {issue.available}.
              <button class="link" onclick={() => fix(issue)}>Llevar {issue.available}</button>
            {:else}
              {issue.code === 'outOfStock' ? 'se agotó.' : 'ya no está disponible.'}
              <button class="link" onclick={() => fix(issue)}>Quitar</button>
            {/if}
          </li>
        {/each}
      </ul>
    </section>
  {/if}

  <section class="summary">
    <ul class="plain">
      {#each priced.lines as line (line.variantId)}
        <li class="row"><span>{line.quantity} × {line.name}</span><span>{formatCop(line.lineTotalCents)}</span></li>
      {/each}
    </ul>
    {#if priced.discountCents > 0}
      <p class="row muted"><span>Descuentos</span><span>−{formatCop(priced.discountCents)}</span></p>
    {/if}
    <p class="row total"><span>Total</span><strong>{formatCop(priced.totalCents)}</strong></p>
  </section>

  <form class="address" onsubmit={placeOrder}>
    <h2>¿A dónde lo enviamos?</h2>
    <label>Nombre de quien recibe <input required maxlength="120" autocomplete="name" bind:value={address.recipientName} /></label>
    <label>Celular <input required type="tel" pattern="\+?[0-9 ]{'{7,20}'}" autocomplete="tel" bind:value={address.phone} /></label>
    <label>Dirección o indicaciones <input required maxlength="200" placeholder="Vereda, finca, barrio, calle…" bind:value={address.addressLine} /></label>
    <div class="two">
      <label>Municipio <input required maxlength="80" bind:value={address.city} /></label>
      <label>Departamento <input required maxlength="80" bind:value={address.department} /></label>
    </div>

    <button class="button primary" type="submit" disabled={!canPay}>
      {busy ? 'Confirmando…' : `Confirmar pedido por ${formatCop(priced.totalCents)}`}
    </button>
    {#if !connection.online}<p class="muted small">Necesitas conexión para confirmar.</p>{/if}
    <p class="muted small">El pago en línea se habilita en la siguiente versión; por ahora el pedido queda pendiente de pago.</p>
  </form>
{/if}
