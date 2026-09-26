<script lang="ts">
  import { onMount } from 'svelte'
  import { fade } from 'svelte/transition'
  import CartDrawer from './lib/CartDrawer.svelte'
  import Icon from './lib/Icon.svelte'
  import WovenBand from './lib/WovenBand.svelte'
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

    const onScroll = () => (scrolled = window.scrollY > 40)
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
  // On the home page the header floats over the hero photo until the user scrolls.
  const overlay = $derived(section === undefined && connection.online && !scrolled)
</script>

<header class="topbar" class:overlay>
  <div class="topbar-inner">
    <a class="brand" href="#/" aria-label="Lunaris, inicio">
      <svg class="brand-mark" viewBox="0 0 32 32" aria-hidden="true">
        <circle cx="16" cy="16" r="16" fill="var(--jungle)" />
        <path d="M19.5 7a9.5 9.5 0 1 0 5 15.4A8 8 0 0 1 19.5 7z" fill="var(--cream)" />
        <circle cx="22" cy="11" r="1.6" fill="var(--gold)" />
      </svg>
      <span>Lunaris</span>
    </a>

    {#if !connection.online}
      <span class="signal-pill" role="status"><Icon name="signalOff" size={16} /> Sin señal</span>
    {/if}

    <nav class="desktop-nav" aria-label="Principal">
      <a href="#/" class:active={tab === 'shop'}>Tienda</a>
      <a href="#/orders" class:active={tab === 'orders'}>Mis pedidos</a>
      <a href={session.user ? '#/account' : '#/login'} class:active={tab === 'account'}>{session.user ? 'Mi cuenta' : 'Entrar'}</a>
      <a class="cart-pill" href="#/cart" aria-label="Carrito, {count} productos">
        <Icon name="bag" size={18} />
        <span>Carrito</span>
        {#key count}{#if count > 0}<span class="count bump">{count}</span>{/if}{/key}
      </a>
    </nav>
  </div>
</header>

{#if !connection.online}
  <div class="offline-note">
    <Icon name="cloud" size={18} />
    <p>Estás sin señal. Puedes ver el catálogo y armar tu carrito: lo guardamos en tu celular y lo sincronizamos cuando vuelvas a conectarte.</p>
  </div>
{/if}

<main>
  {#key pageKey}
    <div class="page" in:fade={{ duration: 200 }}>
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
  <WovenBand tone="dark" />
  <div class="footer-inner">
    <div>
      <p class="footer-brand">Lunaris</p>
      <p>Artesanías colombianas, pensadas para llegar donde la señal no llega.</p>
    </div>
    <nav aria-label="Pie de página">
      <a href="#/">Tienda</a>
      <a href="#/orders">Mis pedidos</a>
      <a href="#/creditos">Créditos de fotos</a>
    </nav>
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
