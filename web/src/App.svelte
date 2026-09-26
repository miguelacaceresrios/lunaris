<script lang="ts">
  import { onMount } from 'svelte'
  import { itemCount } from './lib/cart'
  import { route } from './lib/router.svelte'
  import { cart, connection, loadCatalog, logout, restoreSession, session } from './lib/state.svelte'
  import CatalogPage from './pages/CatalogPage.svelte'
  import ProductPage from './pages/ProductPage.svelte'
  import CartPage from './pages/CartPage.svelte'
  import CheckoutPage from './pages/CheckoutPage.svelte'
  import LoginPage from './pages/LoginPage.svelte'
  import OrdersPage from './pages/OrdersPage.svelte'
  import OrderPage from './pages/OrderPage.svelte'

  onMount(() => {
    void loadCatalog()
    void restoreSession()
  })

  const count = $derived(itemCount(cart.lines))
  const [section, param] = $derived(route.segments)
</script>

<header class="topbar">
  <div class="topbar-inner">
    <a class="brand" href="#/">Lunaris</a>
    <nav>
      {#if session.user}
        <a href="#/orders">Mis pedidos</a>
        <button class="link" onclick={() => logout()}>Salir</button>
      {:else if session.ready}
        <a href="#/login">Entrar</a>
      {/if}
      <a class="cart-link" href="#/cart" aria-label="Carrito, {count} productos">
        Carrito{#if count > 0}<span class="badge">{count}</span>{/if}
      </a>
    </nav>
  </div>
  {#if !connection.online}
    <p class="offline" role="status">Sin conexión. Puedes ver el catálogo y armar tu carrito; se sincroniza cuando vuelva la señal.</p>
  {/if}
</header>

<main>
  {#if section === undefined}
    <CatalogPage />
  {:else if section === 'p' && param}
    <ProductPage slug={param} />
  {:else if section === 'cart'}
    <CartPage />
  {:else if section === 'checkout'}
    <CheckoutPage />
  {:else if section === 'login'}
    <LoginPage />
  {:else if section === 'orders' && param}
    <OrderPage id={param} />
  {:else if section === 'orders'}
    <OrdersPage />
  {:else}
    <section class="empty">
      <h1>Página no encontrada</h1>
      <a class="button" href="#/">Ir al catálogo</a>
    </section>
  {/if}
</main>
