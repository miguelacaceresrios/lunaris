// Editorial content per category: where it comes from, what it's made of, who makes it and how
// to care for it. Kept in the frontend because it's copy, not data the shop manages day to day.

export type Craft = {
  // Product that represents the category (photo on the home page, first in "Destacados").
  featured: string
  region: string
  material: string
  title: string
  story: string
  care: string
}

// "Destacados" order for the storefront.
export const categoryOrder = ['sombreros', 'mochilas', 'hamacas', 'textiles', 'cafe']

export const crafts: Record<string, Craft> = {
  sombreros: {
    featured: 'sombrero-vueltiao',
    region: 'Córdoba y Sucre',
    material: 'Caña flecha',
    title: 'Un sombrero que se cuenta en vueltas',
    story:
      'El vueltiao nace del pueblo zenú. La caña flecha se raspa, se seca al sol y se tiñe con barro y hojas antes de trenzarse. Entre más vueltas tiene, más delgada es la trenza y más días de trabajo lleva.',
    care: 'Guárdalo sin aplastar la copa. Si se moja, déjalo secar a la sombra; los buenos vueltiaos se pueden doblar sin perder la forma.',
  },
  mochilas: {
    featured: 'mochila-arhuaca',
    region: 'Sierra Nevada de Santa Marta',
    material: 'Lana de oveja',
    title: 'Tejidas con los colores de la Sierra',
    story:
      'Las mochilas arhuacas se tejen en lana con los tonos naturales de la oveja: crudo, café y negro. Los dibujos no son decoración al azar; hablan del territorio, los caminos y la vida en la Sierra.',
    care: 'Lávala a mano con agua fría y jabón suave. Sécala extendida y a la sombra para que conserve su forma.',
  },
  hamacas: {
    featured: 'chinchorro-wayuu',
    region: 'La Guajira y la costa Caribe',
    material: 'Algodón',
    title: 'Para colgar y quedarse',
    story:
      'En la costa y en los Llanos, la hamaca es parte de la casa. El chinchorro wayuu se teje a mano durante semanas, nudo a nudo, y sus flecos y cabuyeras se refuerzan para durar años.',
    care: 'Lávala a mano o en ciclo suave, sin blanqueador. Sécala a la sombra y cuélgala lejos de la lluvia directa.',
  },
  textiles: {
    featured: 'mola-guna',
    region: 'Urabá y el altiplano',
    material: 'Tela y lana',
    title: 'Capas, puntadas y paciencia',
    story:
      'La mola del pueblo gunadule se hace superponiendo telas de colores y recortándolas a mano, capa por capa, hasta dibujar figuras. El bordado a mano, en cambio, llena la lana de flores puntada a puntada.',
    care: 'Lava a mano con agua fría y no la retuerzas. Plancha por el revés a temperatura baja.',
  },
  cafe: {
    featured: 'cafe-sierra-nevada',
    region: 'Sierra Nevada y Nariño',
    material: 'Café arábica',
    title: 'Cosechado grano a grano',
    story:
      'Café de montaña recogido a mano, solo cuando la cereza está madura, y secado al sol. Los microlotes vienen de una sola finca y se acaban rápido.',
    care: 'Guárdalo en un frasco cerrado, lejos de la luz y la humedad. Si es en grano, muélelo justo antes de preparar.',
  },
}
