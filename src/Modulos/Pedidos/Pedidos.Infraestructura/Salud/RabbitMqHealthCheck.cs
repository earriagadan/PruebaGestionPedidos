using Microsoft.Extensions.Diagnostics.HealthChecks;
using Pedidos.Infraestructura.Mensajeria;

namespace Pedidos.Infraestructura.Salud;

/// <summary>Abre una conexión nueva: así comprueba también las credenciales y la topología, no solo el puerto.</summary>
internal sealed class RabbitMqHealthCheck(ConectorRabbitMq conector) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var conexion = await conector.ConectarAsync("pedidos-salud", cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
