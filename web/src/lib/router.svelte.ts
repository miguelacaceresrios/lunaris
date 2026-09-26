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
