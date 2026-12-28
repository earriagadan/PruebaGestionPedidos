using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Pedidos.Infraestructura.Persistencia;

namespace Pedidos.Infraestructura.Salud;

public static class SaludPedidos
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Solo Oracle es indispensable. Sin Redis o RabbitMQ se pueden crear y listar pedidos, así que el servicio queda
    /// degradado, pero no se debe sacar de circulación.
    /// </summary>
    public static IHealthChecksBuilder AddPedidos(this IHealthChecksBuilder salud) => salud
        .AddDbContextCheck<PedidosDbContext>("oracle", HealthStatus.Unhealthy)
        .AddCheck<RedisHealthCheck>("redis", HealthStatus.Degraded, timeout: Limite)
        .AddCheck<RabbitMqHealthCheck>("rabbitmq", HealthStatus.Degraded, timeout: Limite);
}
