export const toast = $state<{ message: string | null; action: { label: string; href: string } | null; id: number }>({
  message: null,
  action: null,
  id: 0,
})

let timer: ReturnType<typeof setTimeout> | undefined

export function showToast(message: string, action: { label: string; href: string } | null = null) {
  clearTimeout(timer)
  toast.message = message
  toast.action = action
  toast.id++
  timer = setTimeout(() => (toast.message = null), 3000)
}
