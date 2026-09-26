<script lang="ts">
  import Icon from '../lib/Icon.svelte'
  import { describeError } from '../lib/api'
  import { navigate, route } from '../lib/router.svelte'
  import { login, register } from '../lib/state.svelte'

  let mode = $state<'login' | 'register'>('login')
  let email = $state('')
  let password = $state('')
  let showPassword = $state(false)
  let error = $state<string | null>(null)
  let busy = $state(false)

  const next = $derived(route.query.get('next'))

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    busy = true
    error = null
    try {
      await (mode === 'login' ? login(email, password) : register(email, password))
      navigate(next ?? '/')
    } catch (e) {
      error = describeError(e)
    } finally {
      busy = false
    }
  }
</script>

<section class="auth-card">
  <div class="auth-banner" aria-hidden="true">
    <img src="/img/sombrero-vueltiao.webp" alt="" />
    <img src="/img/mochila-arhuaca.webp" alt="" />
    <img src="/img/cafe-cerezas.webp" alt="" />
  </div>

  <div class="auth-body">
    <h1>{mode === 'login' ? 'Qué bueno verte de nuevo' : 'Crea tu cuenta'}</h1>
    <p class="muted">
      {#if next === '/checkout'}Entra para terminar tu compra. Tu carrito sigue intacto.
      {:else if mode === 'login'}Entra para ver tus pedidos y comprar más rápido.
      {:else}Solo te pedimos un correo y una contraseña.{/if}
    </p>

    <div class="segmented" role="tablist">
      <button role="tab" aria-selected={mode === 'login'} onclick={() => (mode = 'login')}>Entrar</button>
      <button role="tab" aria-selected={mode === 'register'} onclick={() => (mode = 'register')}>Crear cuenta</button>
    </div>

    <form onsubmit={submit}>
      <label>Correo
        <input type="email" required autocomplete="email" placeholder="tu@correo.com" bind:value={email} />
      </label>
      <label>Contraseña
        <span class="input-with-action">
          <input
            type={showPassword ? 'text' : 'password'}
            required
            minlength={mode === 'register' ? 10 : undefined}
            autocomplete={mode === 'login' ? 'current-password' : 'new-password'}
            bind:value={password}
          />
          <button type="button" class="link" onclick={() => (showPassword = !showPassword)}>{showPassword ? 'Ocultar' : 'Ver'}</button>
        </span>
        {#if mode === 'register'}<small class="muted">Mínimo 10 caracteres. Una frase que recuerdes funciona muy bien.</small>{/if}
      </label>

      {#if error}<p class="notice error" role="alert"><Icon name="alert" size={18} /> {error}</p>{/if}

      <button class="button primary block" type="submit" disabled={busy}>
        {#if busy}<span class="spinner" aria-hidden="true"></span>{/if}
        {mode === 'login' ? 'Entrar' : 'Crear mi cuenta'}
      </button>
    </form>
  </div>
</section>
