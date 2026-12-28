<script lang="ts">
  import { onMount } from 'svelte'
  import { fade } from 'svelte/transition'
  import CartDrawer from './lib/CartDrawer.svelte'
  import Icon from './lib/Icon.svelte'
  import { itemCount } from './lib/cart'
  import { route } from './lib/router.svelte'
  import { cart, connection, loadCatalog, restoreSession, session } from './lib/state.svelte'
  import AccountPage from './pages/AccountPage.svelte'
  import CartPage from './pages/CartPage.svelte'
  import CatalogPage from './pages/CatalogPage.svelte'
  import CheckoutPage from './pages/CheckoutPage.svelte'
  import CreditsPage from './pages/CreditsPage.svelte'
  import LoginPage from './pages/LoginPage.svelte'
  import OrderPage from './pages/OrderPage.svelte'
  import OrdersPage from './pages/OrdersPage.svelte'
  import ProductPage from './pages/ProductPage.svelte'

  let scrolled = $state(false)

  onMount(() => {
    void loadCatalog()
    void restoreSession()

    const onScroll = () => (scrolled = window.scrollY > 8)
    onScroll()
    window.addEventListener('scroll', onScroll, { passive: true })
    return () => window.removeEventListener('scroll', onScroll)
  })

  const count = $derived(itemCount(cart.lines))
  const [section, param] = $derived(route.segments)
  const pageKey = $derived(route.segments.join('/'))
  const tab = $derived(
    section === undefined || section === 'p' ? 'shop' : section === 'cart' || section === 'checkout' ? 'cart' : section === 'orders' ? 'orders' : 'account',
  )
</script>

<header class="topbar" class:scrolled>
  <div class="topbar-inner">
    <a class="brand" href="#/" aria-label="Lunaris, inicio">
      <svg class="brand-mark" viewBox="0 0 24 24" aria-hidden="true">
        <path d="M15 3.5a8.5 8.5 0 1 0 5.5 14.8A7 7 0 0 1 15 3.5z" />
      </svg>
      <span>lunaris</span>
    </a>

    <nav class="desktop-nav" aria-label="Principal">
      <a href="#/" class:active={tab === 'shop'}>Tienda</a>
      <a href="#/orders" class:active={tab === 'orders'}>Pedidos</a>
      <a href={session.user ? '#/account' : '#/login'} class:active={tab === 'account'}>{session.user ? 'Mi cuenta' : 'Entrar'}</a>
    </nav>

    <div class="topbar-end">
      {#if !connection.online}
        <span class="signal-pill" role="status"><Icon name="signalOff" size={15} /> sin señal</span>
      {/if}
      <a class="cart-link" href="#/cart" aria-label="Carrito, {count} productos">
        <Icon name="bag" size={20} />
        <span class="cart-word">Carrito</span>
        {#key count}{#if count > 0}<span class="count bump">{count}</span>{/if}{/key}
      </a>
    </div>
  </div>
</header>

{#if !connection.online}
  <div class="offline-note">
    <Icon name="cloud" size={18} />
    <p>Estás sin señal. Puedes ver la tienda y armar tu carrito; lo guardamos y se sincroniza cuando vuelvas a conectarte.</p>
  </div>
{/if}

<main>
  {#key pageKey}
    <div class="page" in:fade={{ duration: 220 }}>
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
      {:else if section === 'creditos'}
        <CreditsPage />
      {:else if section === 'account'}
        <AccountPage />
      {:else if section === 'admin'}
        <!-- Loaded on demand: customers never download the admin pages. -->
        {#await import('./pages/admin/AdminPage.svelte') then { default: AdminPage }}
          <AdminPage />
        {:catch}
          <p class="notice error" role="alert">No pudimos abrir la administración. Revisa tu conexión y recarga la página.</p>
        {/await}
      {:else if section === 'orders' && param}
        <OrderPage id={param} />
      {:else if section === 'orders'}
        <OrdersPage />
      {:else}
        <section class="empty-state">
          <h1>Esta página no existe</h1>
          <a class="button primary" href="#/">Volver a la tienda</a>
        </section>
      {/if}
    </div>
  {/key}
</main>

<footer class="site-footer">
  <div class="footer-inner">
    <div class="footer-cols">
      <div>
        <p class="footer-lead">Objetos para la casa, hechos en talleres pequeños de Colombia y enviados a donde estés.</p>
      </div>
      <nav aria-label="Tienda">
        <p class="footer-label">Tienda</p>
        <a href="#/">Todo</a>
        <a href="#/cart">Carrito</a>
        <a href="#/orders">Mis pedidos</a>
      </nav>
      <nav aria-label="Más">
        <p class="footer-label">Más</p>
        <a href={session.user ? '#/account' : '#/login'}>Mi cuenta</a>
        <a href="#/creditos">Créditos de fotos</a>
      </nav>
    </div>
    <p class="footer-word" aria-hidden="true">lunaris</p>
  </div>
</footer>

<nav class="tabbar" aria-label="Principal">
  <a href="#/" class:active={tab === 'shop'}><Icon name="home" /><span>Tienda</span></a>
  <a href="#/cart" class:active={tab === 'cart'}>
    <span class="tab-icon"><Icon name="bag" />{#key count}{#if count > 0}<span class="count bump">{count}</span>{/if}{/key}</span>
    <span>Carrito</span>
  </a>
  <a href="#/orders" class:active={tab === 'orders'}><Icon name="receipt" /><span>Pedidos</span></a>
  <a href={session.user ? '#/account' : '#/login'} class:active={tab === 'account'}><Icon name="user" /><span>Cuenta</span></a>
</nav>

<CartDrawer />
