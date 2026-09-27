// Editorial copy per category: where it's made, what it's made of and how to care for it.
// It lives in the frontend because it's copy, not data the shop edits day to day.

export type CategoryStory = {
  // Product that represents the category: its photo on the home page, first in "Destacados".
  featured: string
  origin: string
  material: string
  title: string
  story: string
  care: string
}

// "Destacados" order for the storefront.
export const categoryOrder = ['ceramica', 'textiles', 'bano', 'plantas']

export const stories: Record<string, CategoryStory> = {
  ceramica: {
    featured: 'jarra-ceramica',
    origin: 'Taller en Ráquira',
    material: 'Gres esmaltado',
    title: 'Torneadas una por una',
    story:
      'Cada pieza se tornea a mano y se hornea a alta temperatura, así que no hay dos idénticas. Las pequeñas diferencias de color y de borde vienen con el oficio; no son defectos.',
    care: 'Aguantan lavavajillas, pero duran más lavadas a mano. Evita los cambios bruscos de temperatura.',
  },
  textiles: {
    featured: 'cojin-lino',
    origin: 'Telares en Antioquia',
    material: 'Lino lavado',
    title: 'Lino que mejora con los años',
    story:
      'Lino lavado a la piedra, que llega suave desde el primer día en vez de tener que ablandarse con el uso. Se arruga, y así es como debe verse.',
    care: 'Lava en frío en ciclo suave y sácalo de la secadora apenas húmedo. Nunca uses blanqueador.',
  },
  bano: {
    featured: 'jabon-oliva',
    origin: 'Jabonería en Medellín',
    material: 'Aceites vegetales',
    title: 'Cortados a mano, barra por barra',
    story:
      'Se hacen en tandas pequeñas con aceites vegetales y se dejan curar seis semanas antes de salir. Sin perfumes sintéticos ni colorantes.',
    care: 'Déjalo escurrir en una jabonera con huecos. Si se queda en el agua, se gasta al doble de rápido.',
  },
  plantas: {
    featured: 'macetas-set',
    origin: 'Sabana de Bogotá',
    material: 'Cerámica y vidrio',
    title: 'Para que entre algo verde',
    story:
      'Materas, jarrones y flores secas para esas esquinas que siempre quedan vacías. Las materas llevan agujero y plato; los jarrones aguantan un ramo grande o una sola rama.',
    care: 'Enjuaga los jarrones entre ramo y ramo. Las flores secas duran años lejos del sol directo.',
  },
}
