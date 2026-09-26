<script lang="ts">
  import Icon from '../lib/Icon.svelte'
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

<div class="page-head">
  <h1>Mis pedidos</h1>
</div>

{#if error}
  <p class="notice error"><Icon name="alert" size={18} /> {error}</p>
{:else if !orders}
  <ul class="order-list" aria-busy="true">
    {#each Array(3) as _, i (i)}<li class="order-card skeleton"></li>{/each}
  </ul>
{:else if orders.length === 0}
  <section class="empty-state">
    <Icon name="receipt" size={40} />
    <h2>Aún no tienes pedidos</h2>
    <p class="muted">Cuando compres algo, aquí vas a poder seguirlo.</p>
    <a class="button primary" href="#/">Ir a la tienda</a>
  </section>
{:else}
  <ul class="order-list">
    {#each orders as o (o.id)}
      <li>
        <a class="order-card" href="#/orders/{o.id}">
          <div>
            <p class="order-code">Pedido #{o.id.slice(-6).toUpperCase()}</p>
            <p class="muted small">{dateFormat.format(new Date(o.createdAt))} · {o.itemCount} {o.itemCount === 1 ? 'producto' : 'productos'}</p>
          </div>
          <div class="order-side">
            <strong>{formatCop(o.totalCents)}</strong>
            <span class="status {o.status}">{statusLabel[o.status]}</span>
          </div>
        </a>
      </li>
    {/each}
  </ul>
{/if}
