<script lang="ts">
  import { describeError, request } from '../lib/api'
  import { formatCop } from '../lib/money'
  import { dateFormat, statusLabel } from '../lib/orderStatus'
  import { navigate } from '../lib/router.svelte'
  import { session } from '../lib/state.svelte'
  import type { OrderSummary } from '../lib/types'

  let orders = $state<OrderSummary[] | null>(null)
  let error = $state<string | null>(null)

  $effect(() => {
    if (!session.ready) return
    if (!session.user) return navigate('/login?next=/orders')
    request<OrderSummary[]>('/api/orders')
      .then((o) => (orders = o))
      .catch((e) => (error = describeError(e)))
  })
</script>

<h1>Mis pedidos</h1>

{#if error}
  <p class="notice error">{error}</p>
{:else if !orders}
  <p class="loading">Cargando…</p>
{:else if orders.length === 0}
  <section class="empty">
    <p>Todavía no tienes pedidos.</p>
    <a class="button" href="#/">Ver productos</a>
  </section>
{:else}
  <ul class="orders">
    {#each orders as o (o.id)}
      <li>
        <a class="order-row" href="#/orders/{o.id}">
          <span>
            <strong>{dateFormat.format(new Date(o.createdAt))}</strong>
            <span class="muted small">{o.itemCount} {o.itemCount === 1 ? 'producto' : 'productos'}</span>
          </span>
          <span class="status {o.status}">{statusLabel[o.status]}</span>
          <strong>{formatCop(o.totalCents)}</strong>
        </a>
      </li>
    {/each}
  </ul>
{/if}
