<script lang="ts">
  import { weave } from './weave'

  let { name, url, size = 'card' }: { name: string; url?: string; size?: 'card' | 'large' | 'thumb' } = $props()

  const pattern = $derived(weave(name))
</script>

{#if url}
  <img class="product-image size-{size}" src={url} alt={name} loading="lazy" decoding="async" />
{:else}
  <svg
    class="product-image size-{size}"
    viewBox="0 0 120 120"
    preserveAspectRatio="xMidYMid slice"
    style="background: {pattern.background}"
    aria-hidden="true"
  >
    {@html pattern.markup}
  </svg>
{/if}
