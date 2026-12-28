# Gestión de Pedidos

Mini sistema para crear y listar pedidos, construido como monolito modular con .NET 8, Blazor Server, Oracle, Redis y RabbitMQ.

Las respuestas de la parte teórica están en [respuestas.md](respuestas.md).

- [Cómo levantar el proyecto](#cómo-levantar-el-proyecto)
- [Cómo funciona](#cómo-funciona)
- [Decisiones de diseño](#decisiones-de-diseño)
- [Supuestos](#supuestos)
- [Requisitos no cumplidos exactamente y limitaciones](#requisitos-no-cumplidos-exactamente-y-limitaciones)
- [Qué haría distinto con más tiempo](#qué-haría-distinto-con-más-tiempo)

## Cómo levantar el proyecto

Con Docker y Compose basta un comando, desde la raíz del repositorio:

```
docker compose up -d --build --wait
```

Construye la API y la Web, inicia todo en orden y termina cuando el sistema está listo. La primera vez descarga las imágenes. Deben estar libres los puertos 1521, 5080, 5090, 5672, 6379 y 15672.

Abre <http://localhost:5090> y crea un pedido. Aparece como "Pendiente" y en 1 o 2 segundos pasa a "Confirmado".

| Servicio | Dirección |
|---|---|
| Web, vista Blazor | <http://localhost:5090> |
| Web, listado MVC | <http://localhost:5090/mvc/pedidos> |
| API | <http://localhost:5080/api/pedidos> |
| Estado del sistema | <http://localhost:5080/health> |
| Panel de RabbitMQ | <http://localhost:15672> (usuario `pedidos`, contraseña `DevPassword123`) |

`docker compose stop` detiene los contenedores y conserva los datos; `docker compose down` los elimina junto con los datos.

### Ejecutarlo desde el código

Requiere además el SDK de .NET 8 (8.0.400 o una versión 8.0 posterior). Si el sistema completo está en ejecución, detenlo antes para liberar los puertos.

1. Inicia solo la infraestructura:

   ```
   docker compose up -d --wait oracle redis rabbitmq
   ```

2. Inicia la API, que crea las tablas al arrancar:

   ```
   dotnet run --project src/GestionPedidos.Api
   ```

3. En otra terminal, inicia la Web:

   ```
   dotnet run --project src/GestionPedidos.Web
   ```

### Pruebas

```
dotnet test tests/Pedidos.Tests.Unitarias
dotnet test tests/Pedidos.Tests.Integracion
```

Requieren el SDK de .NET 8. Las de integración necesitan también Docker y tardan poco más de un minuto; usan contenedores propios con puertos aleatorios, así que no alteran los datos del sistema.

### API

| Método | Ruta | Respuesta |
|---|---|---|
| `POST` | `/api/pedidos` | 201 con el pedido creado; 400 si no es válido |
| `GET` | `/api/pedidos?pagina=1&tamanoPagina=10` | 200 con la página; 400 si los parámetros están fuera de rango |
| `GET` | `/health` | 200 si está sano o degradado; 503 si Oracle no responde |

```json
{
  "cliente": "Ana Pérez",
  "items": [
    { "producto": "Teclado", "cantidad": 2, "precioUnitario": 10.50 }
  ],
  "total": 21.00
}
```

Todos los errores usan `ProblemDetails` e incluyen un `traceId` para ubicarlos en el log. Los de validación indican el campo, por ejemplo `items[0].cantidad`. Si Oracle no está disponible, la respuesta es 503.

### Configuración

Las credenciales incluidas son solo para desarrollo local. Se reemplazan con variables de entorno, sin tocar el código:

| Variable | Uso |
|---|---|
| `ConnectionStrings__Oracle`, `ConnectionStrings__Redis`, `ConnectionStrings__RabbitMq` | Conexiones de la API |
| `Api__Url` | Dirección de la API que usa la Web |
| `PEDIDOS_ORACLE_PASSWORD`, `PEDIDOS_ORACLE_APP_USER`, `PEDIDOS_ORACLE_APP_PASSWORD`, `PEDIDOS_RABBITMQ_USER`, `PEDIDOS_RABBITMQ_PASSWORD` | Credenciales con las que Docker Compose crea los contenedores |

Al ejecutar todo con Docker Compose, las cadenas de conexión se arman con esas mismas credenciales. Si ejecutas la API desde el código y las cambiaste, ajusta también sus cadenas de conexión.

## Cómo funciona

```mermaid
flowchart LR
    U[Navegador] --> W[Web<br/>Blazor Server y MVC]
    W -- HTTP --> A[API]
    A -- pedido + evento,<br/>misma transacción --> O[(Oracle)]
    A -- listado --> R[(Redis)]
    O -- eventos pendientes --> P[PublicadorOutbox]
    P -- OrderCreated --> Q[[RabbitMQ]]
    Q --> C[OrderCreatedConsumer]
    C -- Confirmado --> O
    C -- invalida --> R
    Q -- falla repetidamente --> D[[Dead-letter queue]]
```

`PublicadorOutbox` y `OrderCreatedConsumer` son servicios en segundo plano dentro del proceso de la API.

### Organización del código

```
src/
  GestionPedidos.Api        Host HTTP: controladores y traducción de errores
  GestionPedidos.Web        Interfaz Blazor y MVC; solo conoce los contratos y llama a la API por HTTP
  Modulos/Pedidos/
    Pedidos.Contratos       Lo único visible fuera del módulo: solicitudes, respuestas y evento
    Pedidos.Dominio         Reglas de negocio, sin dependencias
    Pedidos.Aplicacion      Casos de uso e interfaces que necesitan
    Pedidos.Infraestructura Oracle, Redis y RabbitMQ
tests/
  Pedidos.Tests.Unitarias   Dominio y casos de uso
  Pedidos.Tests.Integracion API completa contra servicios reales
```

Las dependencias apuntan hacia el dominio. `Pedidos.Infraestructura` expone poco más que `AddModuloPedidos` e `InicializarPedidosAsync`; el `DbContext`, la caché y la mensajería son `internal`, así que otro módulo no podría usarlos directamente.

## Decisiones de diseño

**.NET 8.** Es la versión que indica el enunciado. Su soporte oficial terminó en noviembre de 2026, por lo que en un proyecto nuevo usaría la versión LTS vigente.

**Un módulo y dos hosts.** El alcance es un solo dominio, así que hay un solo módulo; agregar otro sería una carpeta más en `Modulos/`. La Web es un proceso aparte para que el consumo por HTTP sea real y no una llamada interna.

**Outbox para publicar el evento.** Publicar justo después de guardar puede perder el evento si el proceso cae entre ambos pasos, y el pedido quedaría pendiente para siempre. Por eso el evento se guarda en la misma transacción que el pedido y un servicio lo publica después. Se marca como publicado solo cuando RabbitMQ confirma que lo recibió. Como consecuencia, crear pedidos funciona aunque RabbitMQ esté caído.

**Consumidor idempotente.** El outbox garantiza la entrega "al menos una vez", así que puede haber duplicados. Confirmar un pedido ya confirmado no hace nada, y si dos mensajes iguales se procesan a la vez, la columna `ESTADO` actúa como token de concurrencia: solo uno guarda.

**Reintentos y dead-letter queue.** El mensaje se confirma (ack) después de guardar. Si falla, se reintenta 5 veces con esperas de 1, 2, 4, 8 y 16 segundos, y luego pasa a `pedidos.confirmacion.dlq`. Un mensaje ilegible va directo, porque reintentarlo no lo arregla.

**Resiliencia ante caídas.** Cada dependencia se trata según lo que se pierde sin ella:

| Si falla | Qué ocurre |
|---|---|
| Oracle al iniciar | La API lo espera al menos dos minutos antes de rendirse (Polly) |
| Oracle en ejecución | La API responde 503 y el consumidor reintenta (Polly) |
| RabbitMQ | Los pedidos se crean igual; los eventos esperan en el outbox y la reconexión es automática |
| Redis | El listado se lee de Oracle |

La API no reintenta una creación por su cuenta: si se perdió la respuesta de Oracle, no se sabe si el pedido quedó guardado.

**Health checks con dos niveles.** Sin Oracle el sistema no sirve, así que `/health` responde 503. Sin Redis o RabbitMQ se pueden crear y listar pedidos: informa "Degraded" con 200, para que un orquestador no saque de circulación una API que aún funciona.

**Caché con versión en la clave.** Cada página se guarda como `pedidos:v{versión}:p{página}:s{tamaño}` durante 60 segundos. Invalidar es incrementar la versión: una sola operación deja sin uso todas las páginas. La versión se lee antes de consultar Oracle, de modo que un pedido creado entre medio no deja un listado antiguo en la versión nueva. Se invalida al crear y al confirmar. Si Redis falla, se lee de Oracle.

**El total se valida, no se corrige.** El servidor lo recalcula y rechaza el pedido si no coincide: corregirlo en silencio ocultaría un error de quien lo envía.

**Oracle compatible con 12c.** Paginación con `OFFSET/FETCH`, parámetros como bind variables, nombres de hasta 30 caracteres, montos en `NUMBER(18,2)` e identificadores en `RAW(16)`.

**Blazor sin prerender ni reintento al crear.** Con prerender, la carga inicial se ejecutaría dos veces. Y si se pierde la respuesta de una creación, reintentar podría duplicar el pedido; la interfaz lo advierte y pide revisar el listado.

**Listado MVC de solo lectura.** Muestra lo mismo que la tabla de Blazor usando controlador, modelo y vista Razor, y comparte el cliente HTTP. Crear pedidos queda solo en Blazor, para no duplicar el formulario.

**Un Dockerfile para los dos hosts.** Comparten la compilación y cada uno es una etapa final distinta. Los contenedores usan un usuario sin privilegios, y Compose inicia la API solo cuando sus dependencias están sanas.

**Pruebas de integración con contenedores.** Una base en memoria no reproduce los tipos, el SQL ni la concurrencia de Oracle, que es donde están los riesgos.

**Paquetes con versión fijada por seguridad.** `System.Text.Json` y `System.Security.Cryptography.Pkcs` se declaran explícitamente porque las versiones que trae el driver de Oracle tienen vulnerabilidades conocidas.

## Supuestos

- El total es la suma de cantidad por precio unitario, en una sola moneda y sin impuestos ni descuentos.
- Cliente y producto son texto libre (hasta 100 y 200 caracteres): no hay catálogos.
- La cantidad es un entero positivo y el precio es mayor que cero, con dos decimales como máximo.
- El listado muestra un resumen con el número de ítems, del pedido más reciente al más antiguo.
- El tamaño de página va de 1 a 50 (10 por defecto). Una página posterior a la última devuelve una lista vacía.
- El `POST` responde 201 sin cabecera `Location`, porque el alcance no incluye consultar un pedido por id.
- Las fechas se guardan en UTC. Ambas vistas las muestran en la zona horaria del navegador; en MVC las convierte un script y, sin JavaScript, quedan en UTC.
- "Confirmado" significa que el evento se procesó; no hay una confirmación de negocio adicional.

## Requisitos no cumplidos exactamente y limitaciones

**Respecto del enunciado:** el SQL está escrito para Oracle 12c, pero se probó en Oracle XE 21c, la imagen sugerida. No verifiqué el sistema contra un servidor 12c.

**Limitaciones conocidas:**

- Si Oracle está muy lento o una tabla está bloqueada, la API espera sin límite. Probé `CommandTimeout`, pero el driver no interrumpe esa espera, así que no lo dejé. La Web deja de esperar a los 15 segundos.
- Si Oracle cae por más de unos 30 segundos, los mensajes en proceso pueden terminar en la dead-letter queue. No hay reproceso automático: se vuelven a publicar desde el panel de RabbitMQ, en el exchange `pedidos.eventos` con la clave `order.created`.
- Si Redis falla justo al invalidar, el listado puede quedar desactualizado hasta 60 segundos.
- El publicador del outbox está pensado para una sola instancia de la API. Con varias habría publicaciones duplicadas, sin efecto doble gracias al consumidor idempotente.
- Los eventos ya publicados no se eliminan del outbox.
- Las migraciones se aplican al iniciar, lo que es adecuado para una sola instancia.
- Las vistas Blazor y MVC se verificaron a mano; no tienen pruebas automáticas.

## Qué haría distinto con más tiempo

- **Clave de idempotencia en el `POST`**, para que reintentar una creación sea seguro.
- **Trazas distribuidas con OpenTelemetry**, para seguir un pedido desde la Web hasta el consumidor.
- **Varias instancias:** bloquear los eventos pendientes con `FOR UPDATE SKIP LOCKED` y mover las migraciones al despliegue.
- **Operación de la mensajería:** alerta y reproceso de la dead-letter queue, y limpieza periódica del outbox.
- **Protección contra cache stampede**, si el listado tuviera mucho tráfico concurrente.
- **Paginación por cursor**, porque `OFFSET` se vuelve lento en páginas muy lejanas.
- **Autenticación, documentación OpenAPI y pruebas de la interfaz.**
