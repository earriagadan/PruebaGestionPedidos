using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Oracle.EntityFrameworkCore.Infrastructure;
using Pedidos.Aplicacion;
using Pedidos.Infraestructura.Persistencia;

namespace Pedidos.Infraestructura;

/// <summary>Punto de entrada del módulo: es lo único que el host necesita conocer para usarlo.</summary>
public static class ModuloPedidos
{
    public static IServiceCollection AddModuloPedidos(this IServiceCollection services, IConfiguration configuration)
    {
        var cadenaOracle = configuration.GetConnectionString("Oracle")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'ConnectionStrings:Oracle'.");

        services.AddDbContext<PedidosDbContext>(options => options.UseOracle(
            cadenaOracle,
            // Evita sintaxis posterior a 19c, como los literales BOOLEAN de 23ai.
            oracle => oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19)));

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IPedidosRepositorio, PedidosRepositorio>();
        services.AddScoped<CrearPedido>();
        services.AddScoped<ListarPedidos>();

        return services;
    }

    /// <summary>
    /// Aplica las migraciones pendientes. Es adecuado con una sola instancia; en producción sería un paso del despliegue.
    /// </summary>
    public static async Task MigrarPedidosAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PedidosDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }
}
