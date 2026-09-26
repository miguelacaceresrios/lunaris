<script lang="ts">
  import { describeError, request } from '../lib/api'
  import { formatCop } from '../lib/money'
  import { dateFormat, statusLabel } from '../lib/orderStatus'
  import { route } from '../lib/router.svelte'
  import { session } from '../lib/state.svelte'
  import type { Order } from '../lib/types'

  let { id }: { id: string } = $props()

  let order = $state<Order | null>(null)
  let error = $state<string | null>(null)
  let busy = $state(false)

  const isNew = $derived(route.query.has('new'))

  $effect(() => {
    if (!session.ready) return
    order = null
    request<Order>(`/api/orders/${id}`)
      .then((o) => (order = o))
      .catch((e) => (error = describeError(e)))
  })

  async function cancel() {
    if (!confirm('¿Cancelar este pedido?')) return
    busy = true
    try {
      order = await request<Order>(`/api/orders/${id}/cancel`, { method: 'POST' })
    } catch (e) {
      error = describeError(e)
    } finally {
      busy = false
    }
  }
</script>

{#if error}
  <p class="notice error">{error}</p>
{:else if !order}
  <p class="loading">Cargando…</p>
{:else}
  {#if isNew}
    <p class="notice success" role="status">¡Pedido registrado! Guardamos los productos para ti mientras completas el pago.</p>
  {/if}

  <a class="back" href="#/orders">← Mis pedidos</a>
  <h1>Pedido del {dateFormat.format(new Date(order.createdAt))}</h1>
  <p><span class="status {order.status}">{statusLabel[order.status]}</span></p>

  <section class="summary">
    <ul class="plain">
      {#each order.lines as line (line.variantId)}
        <li class="row"><span>{line.quantity} × {line.name}</span><span>{formatCop(line.lineTotalCents)}</span></li>
      {/each}
    </ul>
    {#if order.discountCents > 0}
      <p class="row muted"><span>Descuentos</span><span>−{formatCop(order.discountCents)}</span></p>
    {/if}
    <p class="row total"><span>Total</span><strong>{formatCop(order.totalCents)}</strong></p>
  </section>

  <section>
    <h2>Envío</h2>
    <p>
      {order.shippingAddress.recipientName} · {order.shippingAddress.phone}<br />
      {order.shippingAddress.addressLine}<br />
      {order.shippingAddress.city}, {order.shippingAddress.department}
    </p>
  </section>

  {#if order.status === 'pendingPayment'}
    <button class="button" onclick={cancel} disabled={busy}>Cancelar pedido</button>
  {/if}
{/if}
