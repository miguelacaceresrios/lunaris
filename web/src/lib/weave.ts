// Generates a woven-band pattern (think mochila wayuu / sombrero vueltiao) from a product name.
// Same name, same pattern: products without photos still get a recognizable, stable image,
// and it costs zero bytes over the network.

const palettes = [
  ['#1f4d3a', '#e2a33b', '#f4ead5', '#c0623b'],
  ['#c0623b', '#f4ead5', '#1f4d3a', '#e2a33b'],
  ['#2e3a6e', '#e2a33b', '#f4ead5', '#c0623b'],
  ['#e2a33b', '#2a2118', '#f4ead5', '#c0623b'],
  ['#f4ead5', '#c0623b', '#1f4d3a', '#2e3a6e'],
  ['#6b3a2e', '#f4ead5', '#e2a33b', '#1f4d3a'],
]

function hash(text: string): number {
  let h = 2166136261
  for (const c of text) h = Math.imul(h ^ c.charCodeAt(0), 16777619)
  // Final avalanche so short, similar names still land on different palettes.
  h ^= h >>> 16
  h = Math.imul(h, 0x45d9f3b)
  h ^= h >>> 16
  return h >>> 0
}

const BAND = 20
const SIZE = 120

function band(kind: number, y: number, color: string): string {
  const shapes: string[] = []
  switch (kind) {
    case 0: {
      const points = Array.from({ length: SIZE / 10 + 1 }, (_, i) => `${i * 10},${y + (i % 2 ? 15 : 5)}`)
      shapes.push(`<polyline points="${points.join(' ')}" fill="none" stroke="${color}" stroke-width="3.2" stroke-linejoin="round"/>`)
      break
    }
    case 1:
      for (let x = 10; x < SIZE + 10; x += 20) {
        shapes.push(`<polygon points="${x},${y + 3} ${x + 7},${y + 10} ${x},${y + 17} ${x - 7},${y + 10}" fill="${color}"/>`)
      }
      break
    case 2:
      for (let x = 5; x < SIZE; x += 10) shapes.push(`<circle cx="${x}" cy="${y + 10}" r="2.4" fill="${color}"/>`)
      break
    case 3:
      shapes.push(`<rect x="0" y="${y + 5}" width="${SIZE}" height="3" fill="${color}"/>`)
      shapes.push(`<rect x="0" y="${y + 12}" width="${SIZE}" height="3" fill="${color}"/>`)
      break
    default:
      for (let x = 0; x < SIZE; x += 12) {
        shapes.push(`<polygon points="${x},${y + 16} ${x + 6},${y + 4} ${x + 12},${y + 16}" fill="${color}"/>`)
      }
  }
  return shapes.join('')
}

// Returns SVG markup built only from numbers and the palettes above (no user text inside).
export function weave(name: string): { background: string; markup: string } {
  const h = hash(name)
  const [background, ...inks] = palettes[Math.floor((h / 2 ** 32) * palettes.length)]
  let markup = ''
  for (let i = 0; i < SIZE / BAND; i++) {
    const kind = (h >>> (i * 3)) % 5
    markup += band(kind, i * BAND, inks[(i + (h >>> 7)) % inks.length])
  }
  return { background, markup }
}
