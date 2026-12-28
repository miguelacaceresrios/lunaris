import { expect, test, type APIRequestContext, type Page } from '@playwright/test'
import { execFileSync } from 'node:child_process'
import { createHash, randomUUID } from 'node:crypto'

const password = 'correct-horse-battery'
const eventsSecret = process.env.WOMPI_EVENTS_SECRET ?? 'e2e_events_secret'
const integritySecret = process.env.WOMPI_INTEGRITY_SECRET ?? 'e2e_integrity_secret'

const sha256 = (text: string) => createHash('sha256').update(text).digest('hex')

// Plays the payment provider: checks the link our API signed, sends the signed event and comes back.
async function actAsWompi(page: Page, api: APIRequestContext) {
  await page.route('https://checkout.wompi.co/**', async (route) => {
    const query = new URL(route.request().url()).searchParams
    const reference = query.get('reference')!
    const amount = Number(query.get('amount-in-cents'))
    expect(query.get('signature:integrity')).toBe(
      sha256(`${reference}${amount}COP${query.get('expiration-time')}${integritySecret}`),
    )

    const transaction = { id: `e2e-${randomUUID()}`, status: 'APPROVED', amount_in_cents: amount, currency: 'COP', reference }
    const timestamp = Math.floor(Date.now() / 1000)
    const event = await api.post('/api/payments/wompi/events', {
      data: {
        event: 'transaction.updated',
        data: { transaction },
        signature: {
          properties: ['transaction.id', 'transaction.status', 'transaction.amount_in_cents'],
          checksum: sha256(`${transaction.id}${transaction.status}${amount}${timestamp}${eventsSecret}`),
        },
        timestamp,
      },
    })
    expect(event.status()).toBe(200)

    const back = `${query.get('redirect-url')}&id=${transaction.id}`
    await route.fulfill({ contentType: 'text/html', body: `<script>location.replace(${JSON.stringify(back)})</script>` })
  })
}

async function register(page: Page, email: string) {
  await page.getByRole('tab', { name: 'Crear cuenta' }).click()
  await page.getByLabel('Correo').fill(email)
  await page.getByLabel('Contraseña').fill(password)
  await page.locator('form button[type=submit]').click()
}

test('a customer buys, an admin ships and the customer sees the tracking code', async ({ browser, request }) => {
  const run = randomUUID().slice(0, 8)
  const adminEmail = `admin-${run}@example.com`
  const customer = await (await browser.newContext()).newPage()
  const admin = await (await browser.newContext()).newPage()

  await test.step('the server grants the admin role', async () => {
    await admin.goto('/#/login')
    await register(admin, adminEmail)
    await expect(admin).toHaveURL(/#\/$/)
    execFileSync('dotnet', ['run', '--no-build', '--project', '../src/Lunaris.Api', '--', 'make-admin', adminEmail], { stdio: 'inherit' })

    await admin.goto('/#/login')
    await admin.reload()
    await admin.getByLabel('Correo').fill(adminEmail)
    await admin.getByLabel('Contraseña').fill(password)
    await admin.locator('form button[type=submit]').click()
    await expect(admin).toHaveURL(/#\/$/)
  })

  const product = `Vela ${run}`
  await test.step('the admin adds a product', async () => {
    await admin.goto('/#/admin/products/new')
    await admin.getByLabel('Nombre', { exact: true }).fill(product)
    await admin.getByLabel('Dirección de la foto').fill('/img/sales-bano.webp')
    await admin.getByRole('button', { name: 'Crear producto' }).click()
    await expect(admin.getByRole('heading', { name: product })).toBeVisible()

    const form = admin.locator('form', { hasText: 'Agregar presentación' })
    await form.getByLabel('SKU').fill(`VEL-${run}`)
    await form.getByLabel('Nombre').fill('Grande')
    await form.getByLabel('Precio en pesos').fill('40000')
    await form.getByLabel('Descuento').fill('10')
    await form.getByLabel('Unidades').fill('2')
    await form.getByRole('button', { name: 'Agregar' }).click()
    await expect(admin.getByText('2 en bodega')).toBeVisible()
  })

  await test.step('the customer buys it', async () => {
    await actAsWompi(customer, request)
    await customer.goto(`/#/p/vela-${run}`)
    await customer.getByRole('button', { name: 'Agregar al carrito' }).click()
    await customer.getByRole('link', { name: 'Finalizar compra' }).click()
    await register(customer, `cliente-${run}@example.com`)

    await customer.getByLabel('Nombre de quien recibe').fill('Ana Torres')
    await customer.getByLabel('Celular').fill('300 123 4567')
    await customer.getByLabel('Dirección o indicaciones').fill('Vereda El Alto, finca 3')
    await customer.getByLabel('Municipio').fill('Sonsón')
    await customer.getByLabel('Departamento').fill('Antioquia')
    await customer.getByRole('button', { name: 'Confirmar pedido' }).click()

    await expect(customer.getByText('¡Pedido registrado!')).toBeVisible()
    await customer.getByRole('button', { name: /^Pagar.*36\.000/ }).click()
    await expect(customer.locator('.status')).toHaveText('Pagado', { timeout: 30_000 })
  })

  await test.step('the admin ships it', async () => {
    await admin.goto('/#/admin')
    await admin.getByRole('link', { name: /Ana Torres, Sonsón/ }).first().click()
    await expect(admin.getByText(`VEL-${run}`.toUpperCase())).toBeVisible()
    await admin.getByLabel('Número de guía').fill(`GUIA-${run}`)
    await admin.getByRole('button', { name: 'Marcar como enviado' }).click()
    await expect(admin.locator('.status')).toHaveText('Enviado')
  })

  await customer.reload()
  await expect(customer.locator('.status')).toHaveText('Enviado')
  await expect(customer.getByText(`GUIA-${run}`)).toBeVisible()

  await test.step('the admin marks it as delivered', async () => {
    await admin.getByRole('button', { name: 'Marcar como entregado' }).click()
    await expect(admin.locator('.status')).toHaveText('Entregado')
    await customer.reload()
    await expect(customer.locator('.status')).toHaveText('Entregado')
  })

  await test.step('the customer buys the last unit and the shop cannot fulfil it', async () => {
    await customer.goto(`/#/p/vela-${run}`)
    await customer.getByRole('button', { name: 'Agregar al carrito' }).click()
    await customer.getByRole('link', { name: 'Finalizar compra' }).click()
    await customer.getByLabel('Nombre de quien recibe').fill('Ana Torres')
    await customer.getByLabel('Celular').fill('300 123 4567')
    await customer.getByLabel('Dirección o indicaciones').fill('Vereda El Alto, finca 3')
    await customer.getByLabel('Municipio').fill('Sonsón')
    await customer.getByLabel('Departamento').fill('Antioquia')
    await customer.getByRole('button', { name: 'Confirmar pedido' }).click()
    await customer.getByRole('button', { name: /^Pagar.*36\.000/ }).click()
    await expect(customer.locator('.status')).toHaveText('Pagado', { timeout: 30_000 })

    const orderId = /orders\/([0-9a-f-]+)/.exec(customer.url())![1]
    await admin.goto(`/#/admin/orders/${orderId}`)
    await admin.getByRole('button', { name: 'No puedo cumplir este pedido' }).click()
    await admin.getByLabel('Motivo').fill('La vela llegó rota')
    await admin.getByLabel('Volver a poner los productos a la venta').uncheck()
    await admin.getByRole('button', { name: 'Cancelar pedido pagado' }).click()
    await expect(admin.locator('.status')).toHaveText('Cancelado')
    await expect(admin.getByText('Por devolver')).toBeVisible()

    await customer.reload()
    await expect(customer.getByText(/La vela llegó rota.*Te vamos a devolver el dinero/s)).toBeVisible()
  })
})
