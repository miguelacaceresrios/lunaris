# ADR 0001 — Concurrencia de inventario: reservas con TTL y bloqueo optimista

- Estado: aceptado
- Fecha: 2026-09-26

## Contexto

Varios compradores pueden intentar pagar la última unidad al mismo tiempo. El pago con la pasarela tarda (minutos, a veces más si el usuario tiene mala conexión), así que el stock debe quedar apartado durante el checkout y volver al inventario si el pago nunca llega. Requisito duro: cero sobreventa.

## Decisión

1. **Stock en su propia tabla** (`StockItems`, 1:1 con la variante) con `OnHand` (unidades físicas) y `Reserved` (apartadas). `Available = OnHand - Reserved`. Separarlo de `ProductVariants` evita que editar el precio o el nombre compita con el tráfico del checkout.
2. **Reserva al iniciar el checkout** (`Reservation` + líneas), todo o nada, con expiración (`ExpiresAt`, 15 min por defecto). Estados: `Active → Committed | Released | Expired`.
3. **Bloqueo optimista con `rowversion`** en `StockItems` y en `Reservations`. Cada operación lee, aplica las reglas del dominio y guarda en un único `SaveChanges` (una transacción). Si otra transacción modificó las mismas filas, SQL Server no actualiza la fila, EF lanza `DbUpdateConcurrencyException` y la operación completa se reintenta sobre datos frescos (hasta 10 intentos, con *jitter*).
4. **Expiración por barrido**: un `BackgroundService` libera por lotes las reservas vencidas, cada una en su propia unidad de trabajo.
5. **Pago tardío**: si el pago se confirma después de que la reserva expiró, se intenta tomar el stock de nuevo; si ya se vendió, el resultado es `StockUnavailable` (la fase de pagos lo convertirá en reembolso/revisión). Una reserva `Active` con TTL vencido que aún no barrió el worker se confirma normalmente: las unidades siguen apartadas.
6. **Defensa en profundidad**: `CHECK (OnHand >= 0)` y `CHECK (Reserved >= 0 AND Reserved <= OnHand)` en la base. Aunque un bug saltara el dominio, la base rechaza un estado sobrevendido.

## Alternativas consideradas

- **Bloqueo pesimista** (`UPDLOCK`/`SELECT ... FOR UPDATE`): correcto, pero mantiene locks durante la lectura y complica los reintentos con la estrategia de reconexión de EF. Con poca contención (lo normal en una tienda pequeña) el optimista no bloquea a nadie.
- **`UPDATE` condicional atómico** (`SET Reserved = Reserved + @q WHERE OnHand - Reserved >= @q`): muy eficiente para un solo ítem bajo alta contención, pero reparte las reglas de negocio entre SQL y C# y complica reservas de varias líneas. Es la vía de escape si un producto "hot" genera demasiados reintentos.
- **Descontar stock solo al confirmar el pago**: sin reservas no hay que expirar nada, pero dos personas pueden pagar la misma unidad y una termina en reembolso. Inaceptable.
- **Expirar con un job de SQL Agent o Azure Function**: añade infraestructura; el `BackgroundService` basta mientras haya una instancia. Con varias instancias sigue siendo correcto (el rowversion evita dobles liberaciones), solo hay trabajo duplicado.

## Consecuencias

- Bajo contención extrema sobre un mismo SKU aumentan los reintentos; agotados, la operación falla con `DbUpdateConcurrencyException` y la API deberá responder 409 para que el cliente reintente.
- La lógica de estados vive en el dominio (`Reservation`, `StockItem`) y se prueba sin base de datos con property-based testing; la concurrencia real se prueba contra SQL Server en Testcontainers (50 compradores simultáneos por la última unidad: gana exactamente uno).
- El stock "reservado" es visible como no disponible durante el TTL aunque el usuario abandone el checkout; el TTL es configurable (`InventoryOptions`).
