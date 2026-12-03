# Guía de integración: consumidor de pedidos del bus Ruwaytech

Ejemplo de referencia en .NET 11 para recibir los eventos de pedidos desde RabbitMQ. Puedes usarlo tal cual o tomarlo como modelo en tu propio sistema.

## Contenido

- [Inicio rápido](#inicio-rápido)
- [Configuración](#configuración)
- [Ver los datos guardados (SQLite)](#ver-los-datos-guardados-sqlite)
- [Problemas frecuentes](#problemas-frecuentes)
- [Contrato](#contrato)
- [Reglas que tu integración debe cumplir](#reglas-que-tu-integración-debe-cumplir)
- [Cómo está organizado](#cómo-está-organizado)
- [Adaptarlo a tu sistema](#adaptarlo-a-tu-sistema)
- [Pruebas](#pruebas)
- [Antes de producción](#antes-de-producción)

## Inicio rápido

Requisitos: [SDK de .NET 11](https://dotnet.microsoft.com/en-us/download/dotnet/11.0), usuario y contraseña **de solo lectura** entregados por TI, e IP autorizada.

Antes de empezar:

- Conéctate a la red interna o la VPN autorizada y comprueba el acceso (QA):
  - Windows (PowerShell): `Test-NetConnection 172.16.11.50 -Port 5672`
  - macOS o Linux: `nc -z -w 5 172.16.11.50 5672 && echo OK`
- Confirma que tu cola exista: aparece cuando se publica el primer pedido de tu empresa.

Desde la carpeta `ruwaytech-bus`:

```bash
dotnet run
```

Si no has creado la [configuración](#configuración), la aplicación pide la cola, el usuario y la contraseña. Verás algo así:

```
Ambiente QA · 172.16.11.50:5672 · orders.<codigo-empresa>
Escuchando orders.<codigo-empresa>. Presiona Ctrl+C para salir.
Guardado: order.to_prepare · ABC-2026-000001 (PaymentSettled) · ABC-2026-000001
```

Se queda escuchando hasta que presiones Ctrl+C. **Los mensajes guardados salen de la cola.**

| Línea en consola | Significado |
| --- | --- |
| `Guardado` | Pedido nuevo guardado y confirmado |
| `Duplicado ignorado` | Ya estaba guardado; solo se confirma |
| `Rechazado y guardado` | Mensaje inválido, apartado en `rejected_events` |
| `No se procesó` | Falló el guardado; vuelve a la cola |
| `Conexión no disponible` | Reintenta solo cada 10 segundos |

## Configuración

`appsettings.json` es la plantilla sin credenciales. Para no escribir los datos en cada ejecución, crea `appsettings.Local.json` junto a ella:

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

Ese archivo está excluido de Git y de la publicación, pero guarda la contraseña en texto plano: protégelo y no lo compartas. La compilación lo copia a `bin/`; si compartes el proyecto comprimido, excluye ese archivo, `bin/` y `obj/`. No pongas contraseñas en `appsettings.json`.

Cada valor se toma en este orden: variable de entorno, `appsettings.Local.json`, `appsettings.json`. Lo que falte se pide por consola. En un servidor, usa las variables de entorno:

| Variable | Valor |
| --- | --- |
| `RUWAYTECH_BUS_ENV` | `qa` (predeterminado) o `prod` |
| `RUWAYTECH_BUS_QUEUE` | Nombre exacto de tu cola |
| `RUWAYTECH_BUS_USERNAME` | Usuario entregado por TI |
| `RUWAYTECH_BUS_PASSWORD` | Contraseña entregada por TI; no la guardes en el repositorio |
| `RUWAYTECH_BUS_STORE_PATH` | Opcional; ruta del archivo SQLite |

En los archivos `appsettings` las claves equivalentes son `Environment`, `Queue`, `Username`, `Password` y `StorePath`, dentro de `Bus`.

## Ver los datos guardados (SQLite)

La consola muestra un resumen de cada mensaje. El JSON completo queda en un archivo SQLite.

### 1. Ubica el archivo

Si no definiste `StorePath`, está en:

| Sistema | Ruta |
| --- | --- |
| Windows | `%LOCALAPPDATA%\RuwaytechBus\received-events.db` |
| macOS | `~/Library/Application Support/RuwaytechBus/received-events.db` |
| Linux | `~/.local/share/RuwaytechBus/received-events.db` |

**Para desarrollo y QA** puedes guardarlo dentro del proyecto, en `data/`, definiendo la ruta completa en `appsettings.Local.json`:

```json
"StorePath": "/ruta/completa/a/ruwaytech-bus/data/received-events.db"
```

La carpeta `data/` está excluida de Git. No guardes la base en `bin/`: se borra al limpiar el proyecto. Si compartes el proyecto comprimido, excluye también `data/`.

### 2. Ábrelo

**Con interfaz gráfica (cualquier sistema):** instala [DB Browser for SQLite](https://sqlitebrowser.org/), elige *Abrir base de datos*, selecciona el archivo y entra a la pestaña *Hoja de datos*.

**Por terminal:** necesitas `sqlite3` (incluido en macOS; en Windows y Linux puede requerir instalación). Primero guarda la ruta en una variable.

macOS:

```bash
DB="$HOME/Library/Application Support/RuwaytechBus/received-events.db"
```

Linux:

```bash
DB="$HOME/.local/share/RuwaytechBus/received-events.db"
```

Base en `data/` (macOS o Linux, desde la carpeta `ruwaytech-bus`):

```bash
DB="data/received-events.db"
```

Windows (PowerShell):

```powershell
$DB = "$env:LOCALAPPDATA\RuwaytechBus\received-events.db"
```

Junto a la base pueden aparecer archivos `-wal` y `-shm`. Son normales; no los borres, porque el `-wal` puede contener pedidos recientes.

### 3. Consulta

Últimos 10 pedidos recibidos:

```bash
sqlite3 -header -column "$DB" "select message_id, event_type, order_code, order_status, received_at from processed_events order by received_at desc limit 10;"
```

JSON completo del último pedido:

```bash
sqlite3 "$DB" "select payload_json from processed_events order by received_at desc limit 1;"
```

JSON de un pedido específico (cambia el código):

```bash
sqlite3 "$DB" "select payload_json from processed_events where order_code = 'ABC-2026-000001';"
```

Mensajes rechazados y su motivo:

```bash
sqlite3 -header -column "$DB" "select id, message_id, reason, received_at from rejected_events order by id desc;"
```

### Tablas

| Tabla | Columnas |
| --- | --- |
| `processed_events` | `message_id`, `event_type`, `order_code`, `order_status`, `payload_json`, `received_at` |
| `rejected_events` | `id`, `message_id`, `payload`, `reason`, `received_at` |

Las fechas están en UTC. Revisa `rejected_events` periódicamente. El archivo puede contener datos personales: protégelo y define cuánto tiempo conservarlo.

## Problemas frecuentes

| Mensaje | Qué revisar |
| --- | --- |
| `None of the specified endpoints were reachable` | VPN, red y autorización de tu IP |
| `ACCESS_REFUSED` | Usuario, contraseña y permisos |
| `NOT_FOUND - no queue` | Nombre de la cola, o que ya se haya publicado el primer pedido |
| `does not support targeting .NET 11.0` | Instala el SDK de .NET 11 |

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

```
ruwaytech-bus/
├── Program.cs
├── appsettings.json          plantilla de configuración
├── appsettings.Local.json    tus datos (lo creas tú; no se comparte)
├── Configuration/
├── Messaging/
├── Processing/
├── Orders/
├── Storage/
└── data/                     base SQLite, si la configuras aquí
ruwaytech-bus.tests/          pruebas automáticas
```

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

## Pruebas

Desde la carpeta que contiene ambos proyectos:

```bash
dotnet test ruwaytech-bus.tests
```

## Antes de producción

Este ejemplo es una aplicación de consola. Ejecútalo como servicio con reinicio automático y agrega alertas para la pérdida de suscripción y los mensajes rechazados.
