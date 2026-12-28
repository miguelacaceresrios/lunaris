<script lang="ts">
  import type { AdminOrderPage } from '../../lib/adminTypes'
  import { describeError, request } from '../../lib/api'
  import { formatCop } from '../../lib/money'
  import { dateFormat, statusLabel } from '../../lib/orderStatus'
  import { navigate, route } from '../../lib/router.svelte'
  import type { OrderStatus } from '../../lib/types'

  let data = $state<AdminOrderPage | null>(null)
  let error = $state<string | null>(null)

  // Opens on the work to do: paid orders waiting to be shipped.
  const status = $derived(route.query.get('status') ?? 'paid')
  const page = $derived(Number(route.query.get('page')) || 1)

  $effect(() => {
    const query = new URLSearchParams({ page: String(page) })
    if (status !== 'all') query.set('status', status)
    let stale = false
    error = null
    request<AdminOrderPage>(`/api/admin/orders?${query}`)
      .then((d) => !stale && (data = d))
      .catch((e) => !stale && (error = describeError(e)))
    return () => (stale = true)
  })
</script>

<div class="page-head">
  <h1>Pedidos</h1>
  <label class="inline-field">Mostrar
    <select value={status} onchange={(e) => navigate(`/admin?status=${e.currentTarget.value}`)}>
      <option value="paid">Por enviar</option>
      <option value="all">Todos</option>
      {#each Object.entries(statusLabel) as [value, label] (value)}
        {#if value !== 'paid'}<option {value}>{label}</option>{/if}
      {/each}
    </select>
  </label>
</div>

{#if data}
  <p class="muted admin-counts">
    {data.toShip === 1 ? '1 pedido por enviar' : `${data.toShip} pedidos por enviar`}{#if data.refundsPending > 0}{' · '}<a href="#/admin/refunds">{data.refundsPending === 1 ? '1 reembolso pendiente' : `${data.refundsPending} reembolsos pendientes`}</a>{/if}
  </p>
{/if}

{#if error}
  <p class="notice error" role="alert">{error}</p>
{:else if !data}
  <div class="skeleton-block" aria-busy="true"></div>
{:else if data.orders.length === 0}
  <p class="admin-empty">{status === 'paid' ? 'No hay nada por enviar.' : 'No hay pedidos con ese estado.'}</p>
{:else}
  <ul class="order-list">
    {#each data.orders as o (o.id)}
      <li>
        <a class="order-card" href="#/admin/orders/{o.id}">
          <div>
            <p class="order-code">{o.recipientName}, {o.city}</p>
            <p class="muted small">
              #{o.id.slice(-6).toUpperCase()} · {dateFormat.format(new Date(o.createdAt))} · {o.itemCount} {o.itemCount === 1 ? 'producto' : 'productos'}
            </p>
            {#if o.refundPending}<p class="small warn-text">Tiene un reembolso pendiente</p>{/if}
          </div>
          <div class="order-side">
            <strong>{formatCop(o.totalCents)}</strong>
            <span class="status {o.status}">{statusLabel[o.status as OrderStatus]}</span>
          </div>
        </a>
      </li>
    {/each}
  </ul>
  {#if data.pageCount > 1}
    <nav class="pager" aria-label="Páginas">
      {#if data.page > 1}<a href="#/admin?status={status}&page={data.page - 1}">Más recientes</a>{:else}<span></span>{/if}
      <span class="muted">Página {data.page} de {data.pageCount}</span>
      {#if data.page < data.pageCount}<a href="#/admin?status={status}&page={data.page + 1}">Más antiguos</a>{:else}<span></span>{/if}
    </nav>
  {/if}
{/if}
