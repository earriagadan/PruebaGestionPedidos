using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GestionPedidos.Api.Salud;

internal static class SaludExtensions
{
    /// <summary>Responde 200 si está sano o degradado y 503 si no puede atender pedidos.</summary>
    public static void MapSalud(this WebApplication app) =>
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            // Solo el estado de cada componente: el detalle del error queda en el log.
            ResponseWriter = (contexto, reporte) => contexto.Response.WriteAsJsonAsync(new
            {
                Estado = reporte.Status.ToString(),
                Componentes = reporte.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString())
            })
        });

    public static IHealthChecksBuilder AddApi(this IHealthChecksBuilder salud) =>
        salud.AddCheck("api", () => HealthCheckResult.Healthy());
}
