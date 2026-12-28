<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import { navigate } from '../lib/router.svelte'
  import { logout, session } from '../lib/state.svelte'

  $effect(() => {
    if (session.ready && !session.user) navigate('/login?next=/account')
  })

  async function signOut() {
    await logout()
    navigate('/')
  }
</script>

{#if session.user}
  <section class="account">
    <div class="avatar" aria-hidden="true">{session.user.email.charAt(0).toUpperCase()}</div>
    <h1>Mi cuenta</h1>
    <p class="muted">{session.user.email}</p>

    <div class="account-links">
      <a class="list-link" href="#/orders"><Icon name="receipt" /> Mis pedidos</a>
      <a class="list-link" href="#/cart"><Icon name="bag" /> Mi carrito</a>
      {#if session.user.role === 'admin'}
        <a class="list-link" href="#/admin"><Icon name="home" /> Administrar la tienda</a>
      {/if}
      <button class="list-link" onclick={signOut}><Icon name="logout" /> Cerrar sesión</button>
    </div>
  </section>
{/if}
