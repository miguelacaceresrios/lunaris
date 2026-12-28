<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import ProductImage from '../lib/ProductImage.svelte'
  import { ApiError, describeError, request } from '../lib/api'
  import { formatCop } from '../lib/money'
  import { dateFormat, statusLabel } from '../lib/orderStatus'
  import { route } from '../lib/router.svelte'
  import { findVariant, session } from '../lib/state.svelte'
  import type { Order } from '../lib/types'

  let { id }: { id: string } = $props()

  let order = $state<Order | null>(null)
  let error = $state<string | null>(null)
  let busy = $state(false)

  const shipped = $derived(order?.status === 'shipped' || order?.status === 'delivered')
  const paid = $derived(order?.status === 'paid' || shipped)
  const isNew = $derived(route.query.has('new'))
  const closed = $derived(order?.status === 'cancelled' || order?.status === 'expired')

  // The customer usually gets back before the payment notice reaches the server.
  let checksLeft = $state(0)
  const confirming = $derived(checksLeft > 0 && order?.status === 'pendingPayment')

  $effect(() => {
    if (!session.ready) return
    const path = `/api/orders/${id}`
    let timer: ReturnType<typeof setTimeout> | undefined
    let stopped = false
    let left = route.query.has('returning') ? 20 : 0

    async function load() {
      try {
        const loaded = await request<Order>(path)
        if (stopped) return
        order = loaded
        error = null
        checksLeft = loaded.status === 'pendingPayment' ? left : 0
        if (checksLeft > 0) {
          left -= 1
          timer = setTimeout(load, 3000)
        }
      } catch (e) {
        if (!stopped) error = describeError(e)
      }
    }

    order = null
    load()
    return () => {
      stopped = true
      clearTimeout(timer)
    }
  })

  // A 409 means the order moved on (paid, expired) since this page loaded, so show where it is now.
  async function fail(e: unknown) {
    error = describeError(e)
    if (e instanceof ApiError && e.status === 409) {
      order = await request<Order>(`/api/orders/${id}`).catch(() => order)
    }
  }

  async function pay() {
    busy = true
    error = null
    try {
      const { url } = await request<{ url: string }>(`/api/orders/${id}/payment`, { method: 'POST' })
      location.assign(url)
    } catch (e) {
      await fail(e)
      busy = false
    }
  }

  async function cancel() {
    if (!confirm('¿Seguro que quieres cancelar este pedido? Los productos vuelven a la tienda.')) return
    busy = true
    error = null
    try {
      order = await request<Order>(`/api/orders/${id}/cancel`, { method: 'POST' })
    } catch (e) {
      await fail(e)
    } finally {
      busy = false
    }
  }
</script>

{#if error}
  <p class="notice error" role="alert"><Icon name="alert" size={18} /> {error}</p>
{/if}
{#if !order}
  {#if !error}<div class="skeleton-block" aria-busy="true"></div>{/if}
{:else}
  <a class="back" href="#/orders"><Icon name="back" size={18} /> Mis pedidos</a>

  {#if isNew}
    <section class="celebrate">
      <div class="check-circle"><Icon name="check" size={30} /></div>
      <div>
        <h1>¡Pedido registrado!</h1>
        <p>Apartamos tus productos por unos minutos. Paga ahora para asegurarlos.</p>
      </div>
    </section>
  {:else}
    <div class="page-head">
      <h1>Pedido #{order.id.slice(-6).toUpperCase()}</h1>
      <span class="status {order.status}">{statusLabel[order.status]}</span>
    </div>
  {/if}

  <p class="muted">Hecho el {dateFormat.format(new Date(order.createdAt))}</p>

  {#if !closed}
    <ol class="progress" aria-label="Estado del pedido">
      <li class="done"><span><Icon name="check" size={16} /></span> Pedido registrado</li>
      <li class:done={paid} class:current={order.status === 'pendingPayment'}>
        <span>{#if paid}<Icon name="check" size={16} />{:else}2{/if}</span>
        {paid ? 'Pagado' : 'Pago pendiente'}
      </li>
      <li class:done={shipped} class:current={order.status === 'paid'}>
        <span>{#if shipped}<Icon name="check" size={16} />{:else}3{/if}</span>
        {shipped ? 'Enviado' : 'Por enviar'}
      </li>
      <li class:done={order.status === 'delivered'} class:current={order.status === 'shipped'}>
        <span>{#if order.status === 'delivered'}<Icon name="check" size={16} />{:else}4{/if}</span>
        {order.status === 'delivered' ? 'Entregado' : order.status === 'shipped' ? 'En camino' : 'Entrega'}
      </li>
    </ol>
  {/if}

  <div class="order-notices">
    {#if order.cancellationReason}
      <p class="notice warn">
        <Icon name="alert" size={18} /> Tuvimos que cancelar este pedido: {order.cancellationReason}.
        {order.refundPending ? 'Te vamos a devolver el dinero.' : 'Ya te devolvimos el dinero.'}
      </p>
    {:else if closed}
      <p class="notice">Este pedido está {statusLabel[order.status].toLowerCase()}. Los productos volvieron a la tienda.</p>
    {/if}
    {#if order.refundPending && !order.cancellationReason}
      <p class="notice warn"><Icon name="alert" size={18} /> Recibimos un pago que no pudimos usar en este pedido. Te vamos a devolver ese dinero.</p>
    {/if}
    {#if confirming}
      <p class="notice" role="status">Estamos confirmando tu pago. Puede tardar un minuto; no pagues otra vez.</p>
    {/if}
  </div>

  <div class="two-col">
    <section class="panel">
      <h2>Productos</h2>
      <ul class="summary-lines">
        {#each order.lines as line (line.variantId)}
          {@const item = findVariant(line.variantId)}
          <li>
            <ProductImage name={item?.product.name ?? line.name} url={item?.product.imageUrl} size="thumb" />
            <span class="grow">{line.name} <span class="muted small">×&nbsp;{line.quantity}</span></span>
            <span>{formatCop(line.lineTotalCents)}</span>
          </li>
        {/each}
      </ul>
      <div class="totals">
        <p class="row"><span>Subtotal</span><span>{formatCop(order.subtotalCents)}</span></p>
        {#if order.discountCents > 0}
          <p class="row savings"><span>Ahorraste</span><span>−{formatCop(order.discountCents)}</span></p>
        {/if}
        <p class="row total"><span>Total</span><strong>{formatCop(order.totalCents)}</strong></p>
      </div>
    </section>

    <aside class="panel" class:pay-first={order.status === 'pendingPayment'}>
      <h2><Icon name="truck" size={20} /> Envío</h2>
      <p>
        <strong>{order.shippingAddress.recipientName}</strong><br />
        {order.shippingAddress.addressLine}<br />
        {order.shippingAddress.city}, {order.shippingAddress.department}<br />
        <span class="muted">{order.shippingAddress.phone}</span>
      </p>
      {#if order.trackingCode}
        <p class="tracking">Guía <strong>{order.trackingCode}</strong></p>
      {/if}
      {#if order.status === 'pendingPayment'}
        <div class="order-actions">
          <button class="button primary block" onclick={pay} disabled={busy || confirming}>Pagar {formatCop(order.totalCents)}</button>
          <button class="button ghost block danger" onclick={cancel} disabled={busy || confirming}>Cancelar pedido</button>
        </div>
      {/if}
    </aside>
  </div>
{/if}
