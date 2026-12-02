# Consumidor de pedidos Ruwaytech

Aplicación de consola para .NET 11 que lee los eventos `order.to_prepare` y `order.cancelled` de RabbitMQ, en la cola de una empresa. La cola se consulta en modo pasivo; el programa no la crea ni publica mensajes.

## Antes de ejecutarla

- Instala el [SDK oficial de .NET 11](https://dotnet.microsoft.com/en-us/download/dotnet/11.0).
- Solicita al equipo de TI usuario y contraseña de solo lectura y autorización de la IP del servidor.
- Ejecuta la aplicación desde la red interna o la VPN autorizada. Las direcciones `172.16.x.x` no son accesibles desde Internet.
- Verifica conectividad desde PowerShell: `Test-NetConnection 172.16.11.50 -Port 5672` para QA o `172.16.11.51` para producción.
- Asegúrate de que exista al menos un pedido publicado para la empresa; la cola aparece con el primer pedido.

## Ejecutar

Desde la carpeta `integrations/ruwaytech-bus`:

```powershell
dotnet restore
dotnet run
```

Si no defines parámetros, la aplicación usa QA y los solicita al iniciar. La contraseña se escribe sin mostrarse y no se guarda en la configuración.

Para un servicio automatizado, define estas variables en el entorno del proceso:

| Variable | Valor |
| --- | --- |
| `RUWAYTECH_BUS_ENV` | `qa` (predeterminado) o `prod` |
| `RUWAYTECH_BUS_QUEUE` | Nombre exacto, por ejemplo `orders.codigo-empresa` |
| `RUWAYTECH_BUS_USERNAME` | Usuario que entrega TI |
| `RUWAYTECH_BUS_PASSWORD` | Contraseña que entrega TI |
| `RUWAYTECH_BUS_STORE_PATH` | Opcional; ruta del archivo SQLite de eventos |

Ejemplo de PowerShell (reemplaza los dos marcadores por los valores de TI; evita guardar contraseñas en archivos de comandos):

```powershell
$env:RUWAYTECH_BUS_ENV = "qa"
$env:RUWAYTECH_BUS_QUEUE = "orders.<codigo-empresa>"
$env:RUWAYTECH_BUS_USERNAME = "<usuario-de-TI>"
$env:RUWAYTECH_BUS_PASSWORD = "<contraseña-de-TI>"
dotnet run
```

QA usa `172.16.11.50`; producción usa `172.16.11.51`. Ambos usan el puerto `5672` y el virtual host `ecommerce`. La guía indica que esta conexión es sin TLS y solo para la red interna; no la expongas a Internet.

## Pedidos y confirmación

- Cada evento se valida y se guarda con su JSON completo en SQLite antes de confirmar (`ack`) el mensaje.
- El identificador `messageId` es único; si el bus reenvía un evento ya guardado, se confirma sin volver a registrarlo.
- Si ocurre un error al guardar o validar, el mensaje se devuelve a la cola (`nack` con reintento).
- La base de datos queda por defecto en `%LOCALAPPDATA%\RuwaytechBus\received-events.db` (Windows). Puedes cambiarla con `RUWAYTECH_BUS_STORE_PATH`.
- El JSON completo puede contener datos personales del pedido: protege el archivo y define su retención según tus políticas.
- La aplicación no cambia el estado del pedido ni llama a la API REST; solo recibe y conserva los eventos del bus.

Para compilar: `dotnet build`. Para ejecutar la prueba de deduplicación: desde la raíz del proyecto, `dotnet test integrations/ruwaytech-bus.tests/RuwaytechBus.Tests.csproj`.