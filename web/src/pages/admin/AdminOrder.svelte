<script lang="ts">
  import Icon from '../../lib/Icon.svelte'
  import { refundReasonLabel, type AdminOrder } from '../../lib/adminTypes'
  import { describeError, request } from '../../lib/api'
  import { formatCop } from '../../lib/money'
  import { dateFormat, statusLabel } from '../../lib/orderStatus'

  let { id }: { id: string } = $props()

  let data = $state<AdminOrder | null>(null)
  let error = $state<string | null>(null)
  let trackingCode = $state('')
  let busy = $state(false)

  $effect(() => {
    request<AdminOrder>(`/api/admin/orders/${id}`)
      .then((d) => (data = d))
      .catch((e) => (error = describeError(e)))
  })

  async function ship(event: SubmitEvent) {
    event.preventDefault()
    busy = true
    error = null
    try {
      data = await request<AdminOrder>(`/api/admin/orders/${id}/ship`, { method: 'POST', body: { trackingCode } })
    } catch (e) {
      error = describeError(e)
    } finally {
      busy = false
    }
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
      {:else if order.status === 'shipped' && data.shippedAt}
        <p class="tracking">
          Enviado el {dateFormat.format(new Date(data.shippedAt))}<br />
          {#if order.trackingCode}Guía <strong>{order.trackingCode}</strong>{:else}Sin número de guía{/if}
        </p>
      {/if}
    </aside>
  </div>
{:else if !error}
  <div class="skeleton-block" aria-busy="true"></div>
{/if}
