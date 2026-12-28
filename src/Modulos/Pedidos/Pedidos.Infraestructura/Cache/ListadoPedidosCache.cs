using System.Text.Json;
using Microsoft.Extensions.Logging;
using Pedidos.Aplicacion;
using Pedidos.Contratos;
using StackExchange.Redis;

namespace Pedidos.Infraestructura.Cache;

/// <summary>
/// Cache-aside con clave versionada. Cada página se guarda bajo la versión vigente, e invalidar consiste en
/// incrementarla: todas las páginas anteriores dejan de leerse a la vez y expiran solas.
/// </summary>
internal sealed class ListadoPedidosCache(
    IConnectionMultiplexer redis,
    ILogger<ListadoPedidosCache> logger) : IListadoPedidosCache
{
    private const string ClaveVersion = "pedidos:version";

    // Acota cuánto puede durar un listado desactualizado si Redis falla justo al invalidar.
    private static readonly TimeSpan Vigencia = TimeSpan.FromSeconds(60);

    public async Task<PedidosPagina> ObtenerOCargarAsync(
        int pagina,
        int tamanoPagina,
        Func<CancellationToken, Task<PedidosPagina>> cargar,
        CancellationToken cancellationToken)
    {
        // La versión se lee antes de consultar Oracle: si entre medio se crea un pedido, el resultado queda bajo
        // una versión que ya nadie lee.
        var (clave, enCache) = await IntentarLeerAsync(pagina, tamanoPagina, cancellationToken);
        if (enCache is not null)
        {
            logger.LogDebug("Listado {Clave} obtenido de Redis", clave);
            return enCache;
        }

        var datos = await cargar(cancellationToken);
        logger.LogDebug("Listado de la página {Pagina} obtenido de Oracle", pagina);

        if (clave is not null)
        {
            await IntentarGuardarAsync(clave, datos);
        }

        return datos;
    }

    public async Task InvalidarAsync()
    {
        try
        {
            await redis.GetDatabase().StringIncrementAsync(ClaveVersion);
        }
        catch (Exception ex) when (EsFalloDeCache(ex))
        {
            logger.LogWarning(
                ex, "No se pudo invalidar el listado; puede quedar desactualizado hasta {Vigencia}", Vigencia);
        }
    }

    /// <summary>Devuelve la clave nula si Redis no responde, para no intentar guardar después.</summary>
    private async Task<(string? Clave, PedidosPagina? Datos)> IntentarLeerAsync(
        int pagina, int tamanoPagina, CancellationToken cancellationToken)
    {
        string? clave = null;
        try
        {
            var db = redis.GetDatabase();
            var version = (long?)await db.StringGetAsync(ClaveVersion).WaitAsync(cancellationToken) ?? 0;
            clave = $"pedidos:v{version}:p{pagina}:s{tamanoPagina}";

            var contenido = (string?)await db.StringGetAsync(clave).WaitAsync(cancellationToken);
            return (clave, contenido is null ? null : JsonSerializer.Deserialize<PedidosPagina>(contenido));
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "El contenido de {Clave} no es legible; se reemplazará", clave);
            return (clave, null);
        }
        catch (Exception ex) when (EsFalloDeCache(ex))
        {
            logger.LogWarning(ex, "Redis no está disponible; el listado se obtendrá de Oracle");
            return (null, null);
        }
    }

    private async Task IntentarGuardarAsync(string clave, PedidosPagina datos)
    {
        try
        {
            await redis.GetDatabase().StringSetAsync(clave, JsonSerializer.Serialize(datos), Vigencia);
        }
        catch (Exception ex) when (EsFalloDeCache(ex))
        {
            logger.LogWarning(ex, "No se pudo guardar {Clave} en Redis", clave);
        }
    }

    // RedisTimeoutException hereda de TimeoutException, no de RedisException.
    private static bool EsFalloDeCache(Exception ex) => ex is RedisException or TimeoutException;
}
