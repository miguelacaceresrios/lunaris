<script lang="ts">
  let { name, url, size = 'card' }: { name: string; url?: string; size?: 'card' | 'large' | 'thumb' } = $props()
</script>

{#if url}
  <img class="product-image size-{size}" src={url} alt={name} loading="lazy" decoding="async" />
{:else}
  <!-- No photo yet: a quiet tile with the name instead of a broken image. -->
  <div class="product-image placeholder size-{size}" aria-hidden="true"><span>{name}</span></div>
{/if}
