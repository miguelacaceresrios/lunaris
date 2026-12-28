// The payment page can't come back to a hash route, so it returns to /?order=<id>&id=<transaction>.
const paidOrder = new URLSearchParams(location.search).get('order')
if (paidOrder && /^[0-9a-f-]{36}$/i.test(paidOrder)) {
  history.replaceState(null, '', `${location.pathname}#/orders/${paidOrder}?returning=1`)
}

// Hash routing: works from the service worker cache without server-side rewrites.
export const route = $state<{ segments: string[]; query: URLSearchParams }>(parse())

function parse() {
  const [path, search = ''] = (location.hash.slice(1) || '/').split('?')
  return { segments: path.split('/').filter(Boolean), query: new URLSearchParams(search) }
}

window.addEventListener('hashchange', () => {
  Object.assign(route, parse())
  window.scrollTo(0, 0)
})

export function navigate(path: string) {
  location.hash = path
}
