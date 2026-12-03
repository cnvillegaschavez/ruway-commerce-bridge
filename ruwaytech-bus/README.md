# Guía de integración: consumidor de pedidos del bus Ruwaytech

Ejemplo de referencia en .NET 11 para recibir los eventos de pedidos desde RabbitMQ. Puedes usarlo tal cual o tomarlo como modelo en tu propio sistema.

## Contrato

| Dato | Valor |
| --- | --- |
| Servidor QA / producción | `172.16.11.50` / `172.16.11.51` |
| Puerto / virtual host | `5672` / `ecommerce` |
| Cola | `orders.<codigo-empresa>` |
| Eventos | `order.to_prepare`, `order.cancelled` |

La conexión es sin TLS y solo para la red interna o la VPN autorizada; no la expongas a Internet.

Campos que este ejemplo exige. El mensaje puede traer más, y el JSON completo se conserva.

| Campo | Ubicación |
| --- | --- |
| `messageId` | Propiedad AMQP del mensaje |
| `type` | JSON |
| `order.code` | JSON |
| `order.status` | JSON |

```json
{
  "type": "order.to_prepare",
  "order": { "code": "ABC-2026-000001", "status": "PaymentSettled" }
}
```

## Reglas que tu integración debe cumplir

1. **Confirma (`ack`) solo después de guardar.** Si confirmas antes y tu sistema falla, el pedido se pierde.
2. **Sé idempotente por `messageId`.** El bus puede reenviar un mensaje.
3. **No reintentes sin límite un mensaje inválido.** Apártalo con el motivo y confírmalo.
4. **Si falla el guardado, devuelve el mensaje** (`nack` con reintento) después de una pausa.
5. **Vuelve a suscribirte** si se pierde la conexión, el canal o la suscripción.
6. **No crees ni modifiques la cola.** Usa solo la declaración pasiva.

## Cómo está organizado

| Carpeta o archivo | Responsabilidad |
| --- | --- |
| `Program.cs` | Crea las piezas y las conecta |
| `Configuration/` y `appsettings.json` | Lee y valida la configuración |
| `Messaging/RabbitMqOrderListener.cs` | Conexión, suscripción y reconexión (reglas 5 y 6) |
| `Messaging/OrderDeliveryHandler.cs` | `ack` y `nack` (reglas 1 y 4) |
| `Processing/` | Decide si un mensaje se guarda o se rechaza (regla 3) |
| `Orders/` | Modelo y validación del evento |
| `Storage/` | Interfaces de guardado y ejemplo con SQLite (regla 2) |

### Principios SOLID aplicados

- **Responsabilidad única:** conexión, confirmación, validación y guardado están en clases distintas.
- **Abierto/cerrado e inversión de dependencias:** el procesamiento depende de interfaces, así que puedes cambiar SQLite sin modificarlo.
- **Sustitución de Liskov:** cualquier implementación que respete el contrato documentado en las interfaces funciona igual.
- **Segregación de interfaces:** guardar pedidos y guardar rechazados son contratos separados y pequeños.

## Adaptarlo a tu sistema

Implementa `IOrderEventStore` e `IRejectedMessageStore` (base de datos, ERP, etc.) y cámbialas en `Program.cs`:

```csharp
var processor = new OrderMessageProcessor(miAlmacenDePedidos, miAlmacenDeRechazados);
```

`TryRecordAsync` debe guardar de forma duradera, devolver `false` si el `messageId` ya existía y lanzar una excepción si no pudo guardar. Si tu lógica de negocio es lenta, guarda primero y procesa después.

Para admitir un evento nuevo, agrégalo en `Orders/OrderEventTypes.cs`.

## Ejecutar

Requisitos: [SDK de .NET 11](https://dotnet.microsoft.com/en-us/download/dotnet/11.0), usuario y contraseña **de solo lectura** entregados por TI, e IP autorizada.

Desde la carpeta `ruwaytech-bus`:

```bash
dotnet run
```

### Configuración

Para no escribir los datos en cada ejecución, crea `appsettings.Local.json` junto a `appsettings.json`:

```json
{
  "Bus": {
    "Environment": "qa",
    "Queue": "orders.<codigo-empresa>",
    "Username": "<usuario>",
    "Password": "<contraseña>"
  }
}
```

Ese archivo está excluido de Git y de la publicación, pero guarda la contraseña en texto plano: protégelo y no lo compartas. No pongas contraseñas en `appsettings.json`.

Cada valor se toma en este orden: variable de entorno, `appsettings.Local.json`, `appsettings.json`. Lo que falte se pide por consola. En un servidor, usa las variables de entorno:

| Variable | Valor |
| --- | --- |
| `RUWAYTECH_BUS_ENV` | `qa` (predeterminado) o `prod` |
| `RUWAYTECH_BUS_QUEUE` | Nombre exacto de tu cola |
| `RUWAYTECH_BUS_USERNAME` | Usuario entregado por TI |
| `RUWAYTECH_BUS_PASSWORD` | Contraseña entregada por TI; no la guardes en el repositorio |
| `RUWAYTECH_BUS_STORE_PATH` | Opcional; ruta del archivo SQLite |

Al ejecutarlo, los mensajes que se guardan salen de la cola.

## Datos guardados

SQLite guarda los pedidos en `processed_events` y los mensajes inválidos en `rejected_events`; revisa esta última periódicamente. El archivo queda por defecto en la carpeta de datos locales del usuario, bajo `RuwaytechBus/received-events.db`. Puede contener datos personales: protégelo y define cuánto tiempo conservarlo.

## Antes de producción

Este ejemplo es una aplicación de consola. Ejecútalo como servicio con reinicio automático y agrega alertas para la pérdida de suscripción y los mensajes rechazados.

## Pruebas

Desde la carpeta que contiene ambos proyectos:

```bash
dotnet test ruwaytech-bus.tests
```
