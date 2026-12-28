# Respuestas — Parte teórica

## C# 12 / .NET 8+

### 1. [BASE] ¿Qué son los "primary constructors" introducidos en C# 12? Da un ejemplo y menciona un caso donde evitarías usarlos.

Es una forma más corta de escribir el constructor: los parámetros van al lado del nombre de la clase y se pueden usar en cualquier parte de ella. Me gustan para la inyección de dependencias, porque ahorran declarar campos y asignarlos uno por uno:

```csharp
public sealed class ListarPedidos(IPedidosRepositorio repositorio, IListadoPedidosCache cache)
```

Los evitaría cuando hay que validar algo antes de crear el objeto. En este proyecto, `Pedido` tiene un constructor privado y un método `Crear` que revisa las reglas primero.

### 2. [BASE] ¿Cuál es la diferencia entre un record y una clase normal? ¿Cuándo usarías un record struct en vez de un record (class)?

Dos records con los mismos datos se consideran iguales; dos objetos de una clase normal no, aunque tengan lo mismo adentro. Por eso uso records para datos que solo se transportan, como la respuesta de una API, y clases para cosas con identidad propia: dos pedidos iguales siguen siendo dos pedidos.

El `record struct` lo dejaría para datos muy pequeños que se crean en grandes cantidades, como una coordenada, porque le da menos trabajo al recolector de basura.

### 3. [INTERMEDIO] Explica qué problema resuelven las "collection expressions" de C# 12 (ej. int[] x = [1, 2, 3]) frente a la sintaxis anterior.

Antes cada tipo de colección se creaba de una manera distinta: un arreglo de una forma, una lista de otra, una vacía de otra. Ahora se escribe igual para todas y el compilador se encarga del resto.

También es cómodo para juntar colecciones: `int[] todos = [..primeros, ..ultimos];`. Lo único que hay que recordar es que se debe indicar el tipo, porque `var x = [1, 2, 3];` no compila.

### 4. [INTERMEDIO] ¿Qué diferencia hay entre IEnumerable<T>, IQueryable<T> e IAsyncEnumerable<T>? Da un ejemplo de un bug de performance real que hayas visto (o pueda ocurrir) por confundir IEnumerable con IQueryable.

`IEnumerable` trabaja con datos en memoria. `IQueryable` es una consulta que todavía no se ejecuta y que se traduce a SQL. `IAsyncEnumerable` va entregando los datos de a poco, sin bloquear mientras espera.

Un caso que puede ocurrir: un repositorio devuelve `IEnumerable` y después alguien le agrega un `Where`. El resultado es correcto, pero el filtro se hace en la aplicación y no en la base, así que se leen muchas más filas de las necesarias. En desarrollo, con cien registros, nadie lo nota; en producción, con millones, sí.

### 5. [AVANZADO] ¿Qué es Native AOT en .NET 8? Menciona dos limitaciones que impone (por ejemplo, respecto a reflection o serialización dinámica).

Es publicar la aplicación ya compilada a código nativo, en vez de compilarla mientras se ejecuta. Parte más rápido y ocupa menos memoria, lo que sirve para funciones en la nube o herramientas de consola.

El costo es que se pierde lo dinámico. Primero, no se puede generar código en ejecución, y algunas librerías dependen de eso. Segundo, reflection queda limitada, porque se elimina el código que parece no usarse; para serializar JSON, por ejemplo, hay que indicar los tipos de antemano. En este proyecto no serviría: MVC y Blazor Server no lo soportan en .NET 8.

### 6. [AVANZADO] Code reading — Revisa el siguiente fragmento e indica los problemas que encuentres (mínimo 3) y cómo los corregirías:

```csharp
public async void ProcesarPedidos(List<Pedido> pedidos)
{
    foreach (var p in pedidos)
    {
        if (p.Estado == "Pendiente")
        {
            var resultado = ProcesarAsync(p).Result;
            pedidos.Remove(p);
        }
    }
}
```

1. **`async void`:** quien lo llama no puede esperarlo ni enterarse si falla, y un error puede botar la aplicación. Debe devolver `Task`.
2. **`.Result`:** bloquea el hilo y puede dejar la aplicación pegada. Se cambia por `await`.
3. **Quita elementos de la lista mientras la recorre:** eso lanza una excepción. Hay que recorrer una copia.
4. **El estado es un texto:** si alguien escribe mal "Pendiente", compila igual y nunca coincide. Usaría un `enum`.

```csharp
public async Task ProcesarPedidosAsync(List<Pedido> pedidos, CancellationToken cancellationToken)
{
    var pendientes = pedidos.Where(p => p.Estado == EstadoPedido.Pendiente).ToList();
    foreach (var pedido in pendientes)
    {
        await ProcesarAsync(pedido, cancellationToken);
        pedidos.Remove(pedido);
    }
}
```

También preguntaría qué debe pasar si un pedido falla: si se detiene todo o se sigue con los demás.

## Oracle 12c / SQL

### 7. [BASE] ¿Cuál es la diferencia entre VARCHAR2 y NVARCHAR2 en Oracle? ¿Cuándo usarías cada uno?

`VARCHAR2` guarda el texto con la codificación de la base de datos y `NVARCHAR2` siempre lo guarda en Unicode. Si la base ya está en UTF-8, uso `VARCHAR2` para todo. `NVARCHAR2` lo usaría en una base antigua con una codificación limitada, si una columna necesita caracteres de otros idiomas.

Un detalle que conviene cuidar: `VARCHAR2(100)` normalmente son 100 bytes, no 100 letras, y una "ñ" ocupa dos. Por eso en el proyecto usé `VARCHAR2(100 CHAR)`.

### 8. [BASE] ¿Cómo implementarías paginación de resultados en Oracle 12c? Menciona al menos dos formas (incluyendo la sintaxis moderna OFFSET/FETCH).

La forma moderna, que es la que usa este proyecto:

```sql
SELECT id, cliente FROM pedidos
ORDER BY fec_creacion DESC, id DESC
OFFSET :salto ROWS FETCH NEXT :tamano ROWS ONLY;
```

Y la clásica, numerando las filas, que también sirve en versiones anteriores a 12c:

```sql
SELECT id, cliente FROM (
  SELECT id, cliente, ROW_NUMBER() OVER (ORDER BY fec_creacion DESC, id DESC) AS rn FROM pedidos
) WHERE rn > :salto AND rn <= :salto + :tamano ORDER BY rn;
```

En ambas es importante ordenar por algo único. Si solo ordeno por fecha y dos pedidos tienen la misma, uno podría repetirse o desaparecer entre páginas; por eso agrego el `id`.

### 9. [INTERMEDIO] ¿Qué es un "bind variable" en Oracle y por qué es importante usarlo en vez de concatenar valores directamente en el SQL?

Es dejar un espacio en la consulta (`:cliente`) y enviar el valor aparte. Lo primero que se gana es seguridad: lo que escriba el usuario nunca se ejecuta como SQL, así que se evita la inyección.

Lo segundo es rendimiento. Como el texto de la consulta no cambia, Oracle la reconoce y reutiliza el plan que ya calculó. Si concateno los valores, cada consulta le parece nueva y tiene que analizarla desde cero.

### 10. [INTERMEDIO] Explica la diferencia entre un PACKAGE, un PROCEDURE y una FUNCTION en PL/SQL. ¿Bajo qué criterio decides poner lógica en base de datos versus en la capa de aplicación (.NET)?

Un procedure hace algo, una function calcula y devuelve un valor, y un package agrupa varios de ellos que tienen relación, separando lo público de lo interno.

Por defecto dejo las reglas de negocio en .NET, porque ahí es más fácil probarlas, versionarlas y seguirlas. Las llevo a la base cuando hay que procesar muchos datos y no tiene sentido traerlos a la aplicación, o cuando varios sistemas usan la misma base. Lo que sí dejo siempre en la base son las restricciones básicas, como claves y validaciones simples, como última línea de defensa.

### 11. [AVANZADO] Tienes una consulta lenta contra una tabla de 10 millones de filas y el plan de ejecución muestra un FULL TABLE SCAN. Describe el proceso que seguirías para diagnosticar y optimizar (herramientas, hipótesis, qué mirarías primero).

1. **Medir.** Obtener el plan real, no solo el estimado, con `DBMS_XPLAN.DISPLAY_CURSOR` y `ALLSTATS LAST`, y comparar filas estimadas (`E-Rows`) con reales (`A-Rows`).
2. **Preguntar si el full scan es un problema.** Si la consulta devuelve gran parte de la tabla, puede ser lo correcto.
3. **Revisar hipótesis, de la más simple a la más costosa:**
   - No hay un índice útil para el filtro.
   - Hay índice, pero no se puede usar: función sobre la columna (`TRUNC(fecha)`), conversión implícita de tipos o `LIKE '%texto'`.
   - Las estadísticas están desactualizadas (se ve si `E-Rows` y `A-Rows` difieren mucho): `DBMS_STATS`.
4. **Corregir y volver a medir.** Reescribir la condición, crear un índice compuesto (primero las columnas con igualdad y luego las de rango) o particionar si siempre se filtra por fecha. Comparo lecturas lógicas (`Buffers`) y tiempo antes y después.
5. **Revisar el costo.** Cada índice encarece las escrituras, así que verifico que no afecte a otras consultas.

## Arquitectura de aplicaciones y APIs

### 12. [BASE] Explica con tus palabras la diferencia entre un monolito modular y una arquitectura de microservicios. Menciona una ventaja y una desventaja de cada uno.

El monolito modular es una sola aplicación, pero ordenada por dentro en partes bien separadas. En microservicios, cada parte es una aplicación aparte, con su propia base de datos y su propio despliegue.

**Monolito modular**

- **Ventaja:** es mucho más simple de operar.
- **Desventaja:** se despliega completo aunque cambie una sola parte.

**Microservicios**

- **Ventaja:** permiten que cada equipo avance a su ritmo.
- **Desventaja:** agregan mucha complejidad: red, datos que tardan en sincronizarse y errores más difíciles de seguir.

Yo partiría con un monolito modular y separaría algo solo cuando haya un motivo real.

### 13. [INTERMEDIO] En un monolito modular en .NET, ¿cómo mantendrías la separación de responsabilidades entre módulos (por ejemplo, para evitar que un módulo referencie directamente el repositorio de datos de otro)?

Trataría de que no dependa de la buena voluntad, sino de que no compile. Cada módulo expone un proyecto pequeño de contratos y todo lo demás queda como `internal`. Si un módulo necesita algo de otro, lo pide por esa puerta o reacciona a un evento, pero nunca va directo a sus tablas.

En este proyecto, la Web solo referencia los contratos. Aunque alguien quisiera usar el repositorio desde una pantalla, no podría.

### 14. [INTERMEDIO] ¿Qué estrategia usarías para versionar una API REST? Compara versionado por URL (/api/v1/...) versus versionado por header.

Usaría la URL. Se ve de inmediato qué versión se está llamando, se puede probar en el navegador y aparece en los logs. El header deja las URL más limpias, pero es fácil olvidarlo y cuesta más darse cuenta de qué pasó cuando algo falla.

Igual, lo más importante es no romper a quien ya usa la API: agregar un campo opcional no necesita una versión nueva, y antes de retirar una hay que avisar con tiempo. En este proyecto no versioné, porque el enunciado definía las rutas.

### 15. [AVANZADO] En un escenario con dos microservicios que deben mantenerse consistentes (ej. Pedidos e Inventario) sin usar una transacción distribuida, ¿qué patrón(es) usarías? Explica brevemente cómo funcionaría.

Usaría una saga: cada servicio hace su parte y avisa con un evento. Pedidos guarda el pedido como pendiente y avisa; Inventario intenta reservar el stock y responde si pudo o no; según eso, Pedidos lo confirma o lo cancela. Si algo falla más adelante, se deshace lo anterior, por ejemplo devolviendo el stock.

La complementaría con un outbox, que consiste en guardar el evento en la misma transacción que el pedido y publicarlo después. Así no queda un pedido guardado sin su aviso. Esa parte está hecha en este proyecto.

### 16. [AVANZADO] ¿Qué diferencias prácticas hay entre comunicación síncrona (HTTP/gRPC) y asíncrona (mensajería) entre servicios? Dado este stack (RabbitMQ disponible), ¿en qué casos elegirías cada una?

En la síncrona, quien llama espera la respuesta, como en una llamada telefónica: es simple y el error se conoce al instante, pero ambos deben estar disponibles y la latencia se acumula. La asíncrona es como dejar un mensaje: queda en la cola aunque el receptor esté caído, lo atiende cuando puede y se absorben picos de carga; a cambio hay consistencia eventual, duplicados y un diagnóstico más difícil.

Usaría HTTP cuando necesito la respuesta para seguir, como mostrar un listado. Usaría RabbitMQ para lo que puede pasar después, como confirmar el pedido o enviar un correo. En este proyecto se ve la ventaja: si RabbitMQ se cae, igual se pueden crear pedidos y se confirman cuando vuelve.

## Blazor Server y MVC

### 17. [BASE] ¿Cuál es la diferencia principal entre Blazor Server y Blazor WebAssembly en cuanto a arquitectura y latencia percibida?

En **Blazor Server** los componentes se ejecutan en el servidor; el navegador envía eventos y recibe cambios de la interfaz por SignalR. Carga rápido y el código no sale del servidor, pero cada interacción hace un viaje de red, así que la latencia se nota, y cada usuario consume memoria del servidor.

En **WebAssembly** la aplicación se descarga y se ejecuta en el navegador. La primera carga es más lenta, pero luego las interacciones locales son inmediatas; solo espera a la red cuando pide datos. Elegiría Server para sistemas internos con buena conexión, y WebAssembly si hay muchos usuarios, redes lentas o uso sin conexión.

### 18. [INTERMEDIO] ¿Qué es el "circuito" en Blazor Server? ¿Qué le ocurre a la UI si se pierde la conexión SignalR y cómo se recupera?

Es la sesión que el servidor mantiene por cada pestaña abierta, con todo lo que el usuario tiene en pantalla. Si se corta la conexión, la página queda visible pero no responde, y Blazor intenta reconectarse solo.

El servidor guarda esa sesión unos minutos (3 por defecto). Si la conexión vuelve antes, el usuario sigue donde estaba. Si no, o si el servidor se reinició, hay que recargar y se pierde lo que no se había guardado. Por eso no dejaría nada importante solo en memoria.

### 19. [INTERMEDIO] En un proyecto ASP.NET Core MVC, describe el flujo de una request desde que llega al Controller hasta que se renderiza la View, mencionando routing, model binding y filtros.

1. **Routing:** la request pasa primero por el middleware (autenticación, archivos estáticos, etc.). El routing mira la URL y el verbo (GET, POST) y decide qué controlador y qué acción la atienden.
2. **Filtros de autorización:** revisan los permisos antes que nada y pueden cortar la request ahí mismo.
3. **Model binding y validación:** toma los datos de la ruta, la query, el formulario o el cuerpo y los convierte en los parámetros de la acción. Los errores de validación quedan anotados en `ModelState`.
4. **Filtros de acción:** se ejecutan justo antes y después de la acción. Sirven para cosas comunes, como registrar o medir.
5. **Acción:** revisa si el modelo es válido, llama a la lógica de negocio y devuelve un resultado, normalmente `View(modelo)`.
6. **Vista:** Razor busca la vista, la combina con el modelo y el layout, y genera el HTML que recibe el navegador. Los filtros de resultado se ejecutan antes y después de este paso.

Si algo falla en la acción, los filtros de excepción pueden capturarlo. Para los errores de toda la aplicación prefiero un manejador global, como el que usa la API de este proyecto.

### 20. [AVANZADO] ¿Qué cuidados hay que tener con operaciones bloqueantes o de larga duración dentro de un componente Blazor Server? ¿Cómo evitarías bloquear el hilo que atiende a otros usuarios del mismo circuito?

En realidad, cada circuito es de un solo usuario. Si bloqueo el código, a esa persona se le congela la pantalla, y al resto lo afecto indirectamente, porque todos comparten los hilos del servidor.

Para evitarlo uso `await` en todo lo que espere a la base o a la red, y nunca `.Result`. Lo que toma mucho tiempo lo sacaría de la pantalla y lo dejaría en un proceso en segundo plano, mostrando el avance. También cancelo lo pendiente cuando el usuario se va de la página. Aquí la confirmación del pedido funciona así: ocurre aparte y la tabla solo consulta el resultado.

## Redis

### 21. [BASE] ¿Para qué casos de uso usarías Redis en un stack como este (cache, sesión, colas, locks, etc.)? Da al menos dos ejemplos concretos de tu experiencia o de un caso hipotético.

**Sesión, de mi experiencia:** hace poco usé Redis para guardar datos de sesión. Es una buena práctica cuando la aplicación corre en más de un servidor, porque el usuario conserva su sesión aunque lo atienda otro o uno se reinicie. Conviene guardar poco, ponerle vencimiento y no dejar ahí nada que no se pueda perder.

**Caché, en este proyecto:** el listado de pedidos se guarda por un minuto para no consultar Oracle cada vez, y se descarta cuando se crea o confirma uno.

Como caso hipotético, también lo usaría para contar solicitudes por cliente y frenar a quien abuse. Para mensajes prefiero RabbitMQ, que está hecho para eso.

### 22. [INTERMEDIO] ¿Qué estrategias de invalidación/actualización de caché conoces (cache-aside, write-through, TTL)? ¿Cuál usarías para el catálogo de productos de un e-commerce que cambia poco?

- **Cache-aside:** busco en la caché; si no está, voy a la base y lo guardo.
- **Write-through:** cada vez que se escribe en la base, se actualiza también la caché.
- **TTL:** el dato vence solo después de un tiempo.

Para un catálogo que cambia poco usaría cache-aside, borrando el producto de la caché cuando alguien lo edita, y además un vencimiento largo por si ese borrado falla. El precio y el stock los revisaría igual en la base al momento de comprar.

### 23. [AVANZADO] ¿Cómo evitarías el problema de "cache stampede" (muchas requests golpeando la base de datos al mismo tiempo cuando expira una key muy solicitada)?

La idea es que solo uno vaya a la base y el resto espere ese resultado. En un solo servidor basta un semáforo por clave; con varios, usaría un lock en Redis que venza solo, por si quien lo tomó se cae.

Otras dos ayudas: seguir mostrando el dato anterior mientras se busca el nuevo, y variar un poco los tiempos de vencimiento para que no caduquen todas las claves juntas. En este proyecto no lo implementé porque la consulta es liviana, pero lo dejé anotado en el README.

## RabbitMQ

### 24. [BASE] Explica la diferencia entre un exchange tipo direct, topic y fanout en RabbitMQ.

El exchange es quien reparte los mensajes entre las colas, y el tipo define cómo decide:

- **Direct:** los envía a las colas que tienen exactamente la misma clave, como `order.created`.
- **Topic:** acepta comodines, así que una cola puede pedir `order.*` y recibir todo lo relacionado con pedidos.
- **Fanout:** los envía a todas las colas, sin mirar la clave.

Aquí usé direct porque hay un solo tipo de evento. Si hubiera muchos, elegiría topic.

### 25. [INTERMEDIO] ¿Cómo garantizarías que un mensaje no se pierda si el consumidor falla al procesarlo? Menciona ack/nack y dead-letter queue.

Haría el ack solo al terminar de guardar. Si el consumidor se cae antes, RabbitMQ entrega el mensaje de nuevo. Si falla el proceso, reintentaría algunas veces, esperando cada vez un poco más, por si es algo pasajero.

Si sigue fallando, hago un nack sin devolverlo a la cola y queda en la dead-letter queue, donde alguien puede revisarlo. Devolverlo siempre a la cola sería un error, porque quedaría dando vueltas para siempre. En el proyecto funciona así, con 5 reintentos. Y esa cola hay que vigilarla; si nadie la mira, sirve de poco.

### 26. [AVANZADO] ¿Cómo diseñarías un consumidor idempotente, de forma que procesar el mismo mensaje dos veces (por un reintento o duplicado) no genere un efecto duplicado en el sistema?

Lo más simple es que repetir la operación no cambie nada. Aquí, si el pedido ya está confirmado, el mensaje repetido se ignora. Cuando eso no alcanza, por ejemplo al descontar stock, guardaría el id de cada mensaje procesado en la misma transacción y descartaría los que ya existan.

También hay que pensar en dos copias que llegan al mismo tiempo, donde ambas leen el pedido como "Pendiente". Para eso, el estado funciona como token de concurrencia: el `UPDATE` incluye el estado que leí, así que solo una copia modifica la fila. La otra no encuentra nada que actualizar, reintenta y ve que el pedido ya está confirmado. Si el efecto ocurre en otro sistema, como un cobro, enviaría una clave de idempotencia para que ese sistema también reconozca el repetido.

## Git / GitHub

### 27. [BASE] Describe brevemente una estrategia de branching que hayas usado o conozcas (Git Flow, trunk-based, GitHub Flow) y cuándo la usarías.

He usado **Git Flow**: `main` refleja producción, `develop` integra el trabajo, y hay ramas `feature/*`, `release/*` y `hotfix/*`. Me parece adecuado cuando hay versiones planificadas, una etapa de certificación o varias versiones en producción. Su costo son más ramas y merges, y ramas largas que acumulan conflictos.

Si el equipo despliega seguido y tiene buenas pruebas automáticas, prefiero **GitHub Flow**: ramas cortas desde `main` y un Pull Request para integrarlas. Es lo que hice en esta entrega, con `feature/gestion-pedidos` hacia `main`.

### 28. [INTERMEDIO] ¿Qué revisarías obligatoriamente en un Pull Request antes de aprobarlo?

Primero, que haga lo que se pidió y no traiga cambios que no corresponden. Después, qué pasa cuando algo sale mal: errores, datos vacíos, dos usuarios a la vez. También que tenga pruebas que realmente fallen si el código se rompe, que no haya contraseñas en el código y que las migraciones no pongan en riesgo los datos.

Por último, que se entienda sin que el autor tenga que explicarlo. En los comentarios trato de dejar claro qué hay que corregir y qué es solo una sugerencia.

### 29. [AVANZADO] ¿Cómo manejarías un conflicto de merge complejo en un archivo generado o sensible (por ejemplo, un .csproj o una migración de Entity Framework Core)?

Si el archivo es generado, no lo arreglo a mano: lo vuelvo a generar. Con una migración que todavía no se aplicó en otros ambientes, borro la mía, me quedo con lo que está en `main`, y la creo de nuevo sobre esa base. Luego reviso el SQL y la pruebo en una base limpia. Si ya se aplicó en un ambiente compartido, no la toco y creo otra que corrija.

Un `.csproj` sí lo resuelvo a mano, porque casi siempre hay que conservar los cambios de ambos lados. Después compilo y corro las pruebas. Y si no entiendo por qué la otra persona hizo su cambio, le pregunto antes de decidir.
