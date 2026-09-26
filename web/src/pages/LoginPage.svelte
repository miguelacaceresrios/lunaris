<script lang="ts">
  import { describeError } from '../lib/api'
  import { navigate, route } from '../lib/router.svelte'
  import { login, register } from '../lib/state.svelte'

  let mode = $state<'login' | 'register'>('login')
  let email = $state('')
  let password = $state('')
  let error = $state<string | null>(null)
  let busy = $state(false)

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    busy = true
    error = null
    try {
      await (mode === 'login' ? login(email, password) : register(email, password))
      navigate(route.query.get('next') ?? '/')
    } catch (e) {
      error = describeError(e)
    } finally {
      busy = false
    }
  }
</script>

<section class="auth">
  <div class="tabs" role="tablist">
    <button role="tab" aria-selected={mode === 'login'} onclick={() => (mode = 'login')}>Entrar</button>
    <button role="tab" aria-selected={mode === 'register'} onclick={() => (mode = 'register')}>Crear cuenta</button>
  </div>

  <form onsubmit={submit}>
    <label>Correo <input type="email" required autocomplete="email" bind:value={email} /></label>
    <label>
      Contraseña
      <input
        type="password"
        required
        minlength={mode === 'register' ? 10 : undefined}
        autocomplete={mode === 'login' ? 'current-password' : 'new-password'}
        bind:value={password}
      />
    </label>
    {#if mode === 'register'}<p class="muted small">Mínimo 10 caracteres. Una frase fácil de recordar funciona bien.</p>{/if}
    {#if error}<p class="notice error" role="alert">{error}</p>{/if}
    <button class="button primary" type="submit" disabled={busy}>{mode === 'login' ? 'Entrar' : 'Crear cuenta'}</button>
  </form>
</section>
