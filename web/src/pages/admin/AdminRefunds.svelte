<script lang="ts">
  import { refundReasonLabel, type AdminRefund } from '../../lib/adminTypes'
  import { ApiError, describeError, request } from '../../lib/api'
  import { formatCop } from '../../lib/money'
  import { dateFormat } from '../../lib/orderStatus'

  let refunds = $state<AdminRefund[] | null>(null)
  let error = $state<string | null>(null)
  let busy = $state(false)

  const load = () =>
    request<AdminRefund[]>('/api/admin/refunds')
      .then((r) => (refunds = r))
      .catch((e) => (error = describeError(e)))

  $effect(() => void load())

  async function markRefunded({ payment, customerEmail }: AdminRefund) {
    if (!confirm(`¿Ya devolviste ${formatCop(payment.amountCents)} a ${customerEmail} en Wompi? Esto no se puede deshacer.`)) return
    busy = true
    error = null
    try {
      await request(`/api/admin/payments/${payment.id}/refunded`, { method: 'POST' })
      refunds = refunds?.filter((r) => r.payment.id !== payment.id) ?? null
    } catch (e) {
      error = describeError(e)
      // Someone else registered it first: refresh the list.
      if (e instanceof ApiError && e.status === 409) await load()
    } finally {
      busy = false
    }
  }
</script>

<div class="page-head"><h1>Reembolsos</h1></div>
<p class="muted">Primero devuelve el dinero en el panel de Wompi y después regístralo aquí.</p>

{#if error}<p class="notice error admin-block" role="alert">{error}</p>{/if}
{#if !refunds}
  {#if !error}<div class="skeleton-block" aria-busy="true"></div>{/if}
{:else if refunds.length === 0}
  <p class="admin-empty">No hay dinero por devolver.</p>
{:else}
  <ul class="payment-list admin-block">
    {#each refunds as r (r.payment.id)}
      <li>
        <div>
          <p class="order-code">{formatCop(r.payment.amountCents)}</p>
          <p>{refundReasonLabel[r.payment.refundReason!]}</p>
          <p class="muted small break">
            {r.customerEmail} · transacción {r.payment.transactionId} · {dateFormat.format(new Date(r.payment.receivedAt))}
          </p>
        </div>
        <div class="order-side">
          <button class="button small" onclick={() => markRefunded(r)} disabled={busy}>Ya lo devolví</button>
          <a class="small" href="#/admin/orders/{r.payment.orderId}">Ver pedido</a>
        </div>
      </li>
    {/each}
  </ul>
{/if}
