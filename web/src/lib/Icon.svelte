<script lang="ts" module>
  const paths = {
    home: ['M3 10.5 12 3l9 7.5V20a1 1 0 0 1-1 1h-5v-6h-6v6H4a1 1 0 0 1-1-1z'],
    bag: ['M5 8h14l-1.2 11.2a2 2 0 0 1-2 1.8H8.2a2 2 0 0 1-2-1.8z', 'M9 8V6a3 3 0 0 1 6 0v2'],
    receipt: ['M6 3h12v18l-3-2-3 2-3-2-3 2z', 'M9 8h6', 'M9 12h6'],
    user: ['M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8z', 'M4 21a8 8 0 0 1 16 0'],
    search: ['M11 18a7 7 0 1 0 0-14 7 7 0 0 0 0 14z', 'm20 20-3.5-3.5'],
    signalOff: ['M4 20v-2', 'M9 20v-6', 'M14 20v-9', 'M19 20V5', 'M3 3l18 18'],
    check: ['m5 12.5 4.5 4.5L19 7'],
    alert: ['M12 3.5 2.5 20h19z', 'M12 10v4', 'M12 17.2v.01'],
    back: ['M19 12H5', 'm11 6-6 6 6 6'],
    arrow: ['M5 12h14', 'm13 6 6 6-6 6'],
    plus: ['M12 5v14', 'M5 12h14'],
    minus: ['M5 12h14'],
    trash: ['M4 7h16', 'M10 11v6', 'M14 11v6', 'M6 7l1 13h10l1-13', 'M9 7V4h6v3'],
    truck: ['M2 6h12v10H2z', 'M14 9h4l3 3v4h-7', 'M6 19a2 2 0 1 0 0-4 2 2 0 0 0 0 4z', 'M17 19a2 2 0 1 0 0-4 2 2 0 0 0 0 4z'],
    lock: ['M6 11h12v10H6z', 'M8 11V7a4 4 0 0 1 8 0v4'],
    leaf: ['M5 19c0-8 5-14 15-15-1 10-7 15-15 15z', 'M5 19 13 11'],
    cloud: ['M7 18a4.5 4.5 0 0 1-.5-9A6 6 0 0 1 18 10a4 4 0 0 1-.5 8z'],
    close: ['M6 6l12 12', 'M18 6 6 18'],
    logout: ['M15 4h4v16h-4', 'M10 8l-4 4 4 4', 'M6 12h10'],
  }

  export type IconName = keyof typeof paths
</script>

<script lang="ts">
  let { name, size = 22 }: { name: IconName; size?: number } = $props()
</script>

<svg
  class="icon"
  width={size}
  height={size}
  viewBox="0 0 24 24"
  fill="none"
  stroke="currentColor"
  stroke-width="1.5"
  stroke-linecap="round"
  stroke-linejoin="round"
  aria-hidden="true"
>
  {#each paths[name] as d (d)}<path {d} />{/each}
</svg>
