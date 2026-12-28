import { expect, test } from 'vitest'
import { ApiError, describeError, OfflineError } from './api'

test('known API messages are shown in Spanish', () => {
  expect(describeError(new ApiError(401, { title: 'Invalid email or password.' }))).toBe('El correo o la contraseña no coinciden.')
})

test('unknown API text never reaches the customer', () => {
  expect(describeError(new ApiError(409, { title: "An order in status Paid can't be cancelled." }))).toBe(
    'Algo cambió mientras tanto. Revisa e intenta de nuevo.',
  )
  expect(describeError(new ApiError(500, { title: 'NullReferenceException' }))).toBe('Algo salió mal. Intenta de nuevo.')
})

test('being offline has its own message', () => {
  expect(describeError(new OfflineError())).toContain('No hay conexión')
})
