<script lang="ts">
  import { navigate, route } from '../../lib/router.svelte'
  import { session } from '../../lib/state.svelte'
  import AdminOrder from './AdminOrder.svelte'
  import AdminOrders from './AdminOrders.svelte'
  import AdminProduct from './AdminProduct.svelte'
  import AdminProducts from './AdminProducts.svelte'
  import AdminRefunds from './AdminRefunds.svelte'

  const section = $derived(route.segments[1] ?? 'orders')
  const id = $derived(route.segments[2])

  $effect(() => {
    if (session.ready && !session.user) navigate(`/login?next=/${route.segments.join('/')}`)
  })
</script>

{#if session.user && session.user.role !== 'admin'}
  <section class="empty-state">
    <h1>Esta parte es para quien administra la tienda</h1>
    <a class="button primary" href="#/">Volver a la tienda</a>
  </section>
{:else if session.user}
  <!-- The API checks the role on every request; hiding the page is only courtesy. -->
  <nav class="admin-nav" aria-label="Administración">
    <a href="#/admin" aria-current={section === 'orders' ? 'page' : undefined}>Pedidos</a>
    <a href="#/admin/refunds" aria-current={section === 'refunds' ? 'page' : undefined}>Reembolsos</a>
    <a href="#/admin/products" aria-current={section === 'products' ? 'page' : undefined}>Productos</a>
  </nav>

  {#if section === 'orders' && id}
    <AdminOrder {id} />
  {:else if section === 'orders'}
    <AdminOrders />
  {:else if section === 'refunds'}
    <AdminRefunds />
  {:else if section === 'products' && id}
    <AdminProduct id={id === 'new' ? null : id} />
  {:else if section === 'products'}
    <AdminProducts />
  {/if}
{/if}
