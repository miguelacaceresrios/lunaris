<script lang="ts">
  import { untrack } from 'svelte'
  import type { AdminProduct, AdminVariant } from '../../lib/adminTypes'
  import { request } from '../../lib/api'

  let {
    variant,
    busy,
    run,
    onchange,
  }: {
    variant: AdminVariant
    busy: boolean
    run: (action: () => Promise<void>) => Promise<void>
    onchange: (product: AdminProduct) => void
  } = $props()

  // Editable copy; saving stock must not discard an unsaved price.
  let form = $state(
    untrack(() => ({
      name: variant.name,
      pesos: variant.priceCents / 100,
      discountPercent: variant.discountPercent,
      isActive: variant.isActive,
    })),
  )
  let delta = $state<number | null>(null)

  const save = (event: SubmitEvent) => {
    event.preventDefault()
    const { pesos, ...rest } = form
    return run(async () =>
      onchange(await request(`/api/admin/variants/${variant.id}`, { method: 'PUT', body: { ...rest, priceCents: Math.round(pesos * 100) } })),
    )
  }

  const adjust = (event: SubmitEvent) => {
    event.preventDefault()
    return run(async () => {
      onchange(await request(`/api/admin/variants/${variant.id}/stock`, { method: 'POST', body: { delta } }))
      delta = null
    })
  }
</script>

<article class="panel variant-row">
  <header>
    <strong>{variant.sku}</strong>
    <span class="muted">
      {variant.onHand} en bodega{#if variant.reserved > 0}, {variant.reserved} {variant.reserved === 1 ? 'apartada' : 'apartadas'} por pagos en curso{/if}
    </span>
  </header>
  <form class="admin-form" onsubmit={save}>
    <label>Nombre <input required maxlength="200" bind:value={form.name} /></label>
    <label>Precio en pesos <input required type="number" min="1" max="1000000000" step="any" inputmode="numeric" bind:value={form.pesos} /></label>
    <label>Descuento (%) <input required type="number" min="0" max="100" step="1" bind:value={form.discountPercent} /></label>
    <label class="check"><input type="checkbox" bind:checked={form.isActive} /> A la venta</label>
    <button class="button small" disabled={busy}>Guardar</button>
  </form>
  <form class="stock-form" onsubmit={adjust}>
    <label>Sumar o restar unidades
      <input required type="number" min="-1000000" max="1000000" step="1" placeholder="+10 o -2" bind:value={delta} />
    </label>
    <button class="button small" disabled={busy}>Ajustar existencias</button>
  </form>
</article>
