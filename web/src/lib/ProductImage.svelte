<script lang="ts">
  // Products without a photo get a colored tile with their initial instead of a broken image.
  let { name, url, size = 'card' }: { name: string; url?: string; size?: 'card' | 'large' | 'thumb' } = $props()

  const hue = $derived([...name].reduce((h, c) => (h * 31 + c.charCodeAt(0)) % 360, 7))
</script>

{#if url}
  <img class="product-image size-{size}" src={url} alt={name} loading="lazy" decoding="async" />
{:else}
  <div class="product-image placeholder size-{size}" style="--hue: {hue}" aria-hidden="true">
    <span>{name.charAt(0)}</span>
  </div>
{/if}
