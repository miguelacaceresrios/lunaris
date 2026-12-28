<script lang="ts">
  import Icon from '../../lib/Icon.svelte'
  import { refundReasonLabel, type AdminOrder } from '../../lib/adminTypes'
  import { ApiError, describeError, request } from '../../lib/api'
  import { formatCop } from '../../lib/money'
  import { dateFormat, statusLabel } from '../../lib/orderStatus'

  let { id }: { id: string } = $props()

  let data = $state<AdminOrder | null>(null)
  let error = $state<string | null>(null)
  let trackingCode = $state('')
  let busy = $state(false)
  let cancelling = $state(false)
  let reason = $state('')
  let returnToStock = $state(true)

  $effect(() => {
    request<AdminOrder>(`/api/admin/orders/${id}`)
      .then((d) => (data = d))
      .catch((e) => (error = describeError(e)))
  })

  async function send(action: 'ship' | 'deliver' | 'cancel', body?: object) {
    busy = true
    error = null
    try {
      data = await request<AdminOrder>(`/api/admin/orders/${id}/${action}`, { method: 'POST', body })
      cancelling = false
    } catch (e) {
      error = describeError(e)
      // Someone else moved the order on: show where it is now.
      if (e instanceof ApiError && e.status === 409) data = await request<AdminOrder>(`/api/admin/orders/${id}`).catch(() => data)
    } finally {
      busy = false
    }
  }

  function ship(event: SubmitEvent) {
    event.preventDefault()
    void send('ship', { trackingCode })
  }

  function cancel(event: SubmitEvent) {
    event.preventDefault()
    void send('cancel', { reason, returnToStock })
  }
</script>

<a class="back" href="#/admin"><Icon name="back" size={18} /> Pedidos</a>
{#if error}<p class="notice error" role="alert">{error}</p>{/if}

{#if data}
  {@const order = data.order}
  <div class="page-head">
    <h1>Pedido #{order.id.slice(-6).toUpperCase()}</h1>
    <span class="status {order.status}">{statusLabel[order.status]}</span>
  </div>
  <p class="muted">{data.customerEmail} · {dateFormat.format(new Date(order.createdAt))}</p>

  <div class="two-col admin-block">
    <div class="stack">
      <section class="panel">
        <h2>Productos</h2>
        <table class="admin-table">
          <thead><tr><th>SKU</th><th>Producto</th><th class="num">Cant.</th><th class="num">Total</th></tr></thead>
          <tbody>
            {#each order.lines as line (line.variantId)}
              <tr><td>{line.sku}</td><td>{line.name}</td><td class="num">{line.quantity}</td><td class="num">{formatCop(line.lineTotalCents)}</td></tr>
            {/each}
          </tbody>
          <tfoot><tr><td colspan="3">Total</td><td class="num"><strong>{formatCop(order.totalCents)}</strong></td></tr></tfoot>
        </table>
      </section>

      <section class="panel">
        <h2>Pagos</h2>
        {#if data.payments.length === 0}
          <p class="muted">Todavía no ha llegado ningún pago.</p>
        {:else}
          <ul class="payment-list">
            {#each data.payments as p (p.id)}
              <li>
                <div>
                  <p class="break">{p.transactionId}</p>
                  <p class="muted small">
                    {dateFormat.format(new Date(p.receivedAt))}{#if p.refundReason} · {refundReasonLabel[p.refundReason]}{/if}
                  </p>
                </div>
                <div class="order-side">
                  <strong>{formatCop(p.amountCents)}</strong>
                  <span class="small" class:warn-text={p.outcome === 'refundPending'}>
                    {p.outcome === 'applied' ? 'Usado en el pedido' : p.outcome === 'refunded' ? 'Devuelto' : 'Por devolver'}
                  </span>
                </div>
              </li>
            {/each}
          </ul>
          {#if order.refundPending}<a href="#/admin/refunds">Ir a reembolsos</a>{/if}
        {/if}
      </section>
    </div>

    <aside class="panel">
      <h2>Envío</h2>
      <p>
        <strong>{order.shippingAddress.recipientName}</strong><br />
        {order.shippingAddress.addressLine}<br />
        {order.shippingAddress.city}, {order.shippingAddress.department}<br />
        <a href="tel:{order.shippingAddress.phone.replaceAll(' ', '')}">{order.shippingAddress.phone}</a>
      </p>
      {#if order.status === 'paid'}
        <form class="order-actions" onsubmit={ship}>
          <label>Número de guía (opcional)
            <input maxlength="80" autocomplete="off" bind:value={trackingCode} />
          </label>
          <button class="button primary block" disabled={busy}>Marcar como enviado</button>
        </form>
        {#if cancelling}
          <form class="order-actions" onsubmit={cancel}>
            <label>Motivo (lo verá el cliente)
              <input required minlength="5" maxlength="200" autocomplete="off" bind:value={reason} />
            </label>
            <label class="check"><input type="checkbox" bind:checked={returnToStock} /> Volver a poner los productos a la venta</label>
            <p class="muted small">El dinero queda en Reembolsos para que lo devuelvas en Wompi.</p>
            <button class="button block danger" disabled={busy}>Cancelar pedido pagado</button>
            <button type="button" class="button ghost block" onclick={() => (cancelling = false)} disabled={busy}>Volver</button>
          </form>
        {:else}
          <button type="button" class="button ghost block danger" onclick={() => (cancelling = true)} disabled={busy}>No puedo cumplir este pedido</button>
        {/if}
      {:else if data.shippedAt}
        <p class="tracking">
          Enviado el {dateFormat.format(new Date(data.shippedAt))}<br />
          {#if order.trackingCode}Guía <strong>{order.trackingCode}</strong>{:else}Sin número de guía{/if}
          {#if data.deliveredAt}<br />Entregado el {dateFormat.format(new Date(data.deliveredAt))}{/if}
        </p>
        {#if order.status === 'shipped'}
          <button class="button primary block" onclick={() => send('deliver')} disabled={busy}>Marcar como entregado</button>
        {/if}
      {:else if order.cancellationReason}
        <p class="tracking">Cancelado: {order.cancellationReason}</p>
      {/if}
    </aside>
  </div>
{:else if !error}
  <div class="skeleton-block" aria-busy="true"></div>
{/if}
