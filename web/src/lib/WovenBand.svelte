<script lang="ts">
  // Decorative strip used as a section divider: zigzag + diamonds, like the border of a mochila.
  let { tone = 'light' }: { tone?: 'light' | 'dark' } = $props()
  const id = `band-${Math.random().toString(36).slice(2, 8)}`
</script>

<svg class="woven-band {tone}" width="100%" height="28" aria-hidden="true">
  <defs>
    <pattern {id} width="48" height="28" patternUnits="userSpaceOnUse">
      <rect width="48" height="28" class="wb-bg" />
      <polyline points="0,9 6,3 12,9 18,3 24,9 30,3 36,9 42,3 48,9" class="wb-zig" />
      <polygon points="12,13 18,19 12,25 6,19" class="wb-a" />
      <polygon points="36,13 42,19 36,25 30,19" class="wb-b" />
      <rect x="0" y="26" width="48" height="2" class="wb-line" />
    </pattern>
  </defs>
  <rect width="100%" height="28" fill="url(#{id})" />
</svg>
