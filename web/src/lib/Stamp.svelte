<script lang="ts">
  // Round "hecho a mano" seal with text running around the edge.
  let { text = 'HECHO A MANO · COLOMBIA · HECHO A MANO · COLOMBIA · ' }: { text?: string } = $props()
</script>

<svg class="stamp" viewBox="0 0 200 200" aria-hidden="true">
  <defs>
    <path id="stamp-circle" d="M100,100 m-74,0 a74,74 0 1,1 148,0 a74,74 0 1,1 -148,0" />
  </defs>
  <circle cx="100" cy="100" r="98" class="stamp-bg" />
  <g class="stamp-ring">
    <text><textPath href="#stamp-circle" textLength="462">{text}</textPath></text>
  </g>
  <path class="stamp-moon" d="M112 66a36 36 0 1 0 22 58 30 30 0 0 1-22-58z" />
  <circle cx="122" cy="82" r="5" class="stamp-dot" />
</svg>
