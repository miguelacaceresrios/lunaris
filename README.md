<h1><img src="docs/banner.svg" alt="lunaris" width="100%"></h1>

Tienda en línea completa: catálogo, carrito, pedidos y pagos con Wompi. API en C# (.NET 10) sobre SQL Server y una PWA en Svelte 5 que abre y conserva el carrito aunque no haya señal.

[![CI](https://github.com/miguelacaceresrios/lunaris/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelacaceresrios/lunaris/actions/workflows/ci.yml)

![Portada de la tienda](docs/tienda.webp)

## Qué resuelve

- **No vende lo que no hay.** El stock se reserva 15 minutos mientras el cliente paga, con concurrencia optimista (`rowversion`). Una prueba lanza 50 compradores contra una sola unidad y solo uno se la lleva.
- **No cobra ni crea pedidos dos veces.** El checkout exige una clave de idempotencia, así que un reintento por mala señal devuelve el mismo pedido.
- **El precio lo pone el servidor.** El cliente confirma un total; si cambió, la API responde 409 y muestra la diferencia antes de cobrar.
- **Ningún pago se pierde.** Solo el evento firmado de Wompi marca un pedido como pagado. Si el dinero llega tarde, repetido o por otro valor, queda registrado como reembolso pendiente con su motivo.
- **Cancelar un pedido pagado no pierde la plata.** En un solo paso se cancela, el pago pasa a reembolsos y el producto vuelve a la venta, salvo que esté dañado. El cliente ve el motivo.
- **Se administra sin tocar código.** Pedidos por enviar con su guía, reembolsos pendientes, productos, precios y existencias.
- **Sesiones que sí se cierran.** Token de acceso de 10 minutos, refresh rotativo en cookie `HttpOnly` y detección de reúso.

![Pedido pendiente de pago](docs/pedido.webp)

![Pedido en la administración](docs/admin.webp)

## Decisiones

Cada una está escrita con sus alternativas y sus costos:

1. [Concurrencia del inventario](docs/adr/0001-inventory-concurrency.md)
2. [Precios en el servidor y checkout idempotente](docs/adr/0002-server-side-pricing-and-checkout.md)
3. [Autenticación](docs/adr/0003-authentication.md)
4. [Frontend y modo sin conexión](docs/adr/0004-frontend-and-offline.md)
5. [Pagos](docs/adr/0005-payments.md)
6. [Administración](docs/adr/0006-administration.md)
7. [Entrega y cancelación de pedidos pagados](docs/adr/0007-delivery-and-cancellation.md)

## Estructura

```
src/Lunaris.Domain           reglas de negocio, sin dependencias
src/Lunaris.Infrastructure   EF Core, inventario, pagos, migraciones
src/Lunaris.Api              endpoints, autenticación, Wompi
web/                         PWA en Svelte 5
tests/                       dominio e integración
```

## Ejecutar

Necesitas .NET 10, Node 24 y Docker.

```bash
cp .env.example .env          # pon una contraseña fuerte para SQL Server
docker compose up -d

dotnet user-secrets -p src/Lunaris.Api set "ConnectionStrings:Lunaris" "Server=localhost,14333;Database=Lunaris;User Id=sa;Password=<la de .env>;TrustServerCertificate=True"
dotnet user-secrets -p src/Lunaris.Api set "Auth:SigningKey" "<32 caracteres aleatorios o más>"
dotnet run --project src/Lunaris.Api
```

En otra terminal:

```bash
cd web
npm ci
npm run dev                   # http://localhost:5173
```

En desarrollo la API aplica las migraciones y carga un catálogo de ejemplo. La referencia de la API queda en `http://localhost:5205/scalar`.

### Administración

Crea una cuenta en la tienda y dale el rol desde el servidor:

```bash
dotnet run --project src/Lunaris.Api -- make-admin ana@example.com
```

Vuelve a entrar y abre **Mi cuenta → Administrar la tienda**. `remove-admin` lo quita y cierra sus sesiones.

### Pagos

Sin configurar Wompi, la tienda funciona y el botón de pagar responde que no está disponible. Para probarlo con las llaves de sandbox:

```bash
dotnet user-secrets -p src/Lunaris.Api set "Wompi:StorefrontUrl" "http://localhost:5173"
dotnet user-secrets -p src/Lunaris.Api set "Wompi:PublicKey" "pub_test_..."
dotnet user-secrets -p src/Lunaris.Api set "Wompi:IntegritySecret" "test_integrity_..."
dotnet user-secrets -p src/Lunaris.Api set "Wompi:EventsSecret" "test_events_..."
```

La URL de eventos en el panel de Wompi es `/api/payments/wompi/events` y tiene que ser pública, así que en local hace falta un túnel.

## Pruebas

```bash
dotnet test                   # la integración levanta SQL Server con Testcontainers
cd web && npm test
```

El CI además hace una compra completa en un navegador con la web, la API y SQL Server reales: registro, pago, envío, entrega y la cancelación de un pedido ya pagado. Solo Wompi lo representa la prueba.

## Lo que falta

- Subir fotos: por ahora se escribe la dirección de la imagen.
- Reembolsos automáticos: el dinero se devuelve en el panel de Wompi y aquí se registra.
- Devoluciones después del envío y cancelar solo una parte del pedido.

Las fotos son CC0 y están acreditadas en la página de créditos de la tienda.

## Licencia

[MIT](LICENSE).
