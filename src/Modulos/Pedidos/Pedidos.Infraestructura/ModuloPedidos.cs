using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Oracle.EntityFrameworkCore.Infrastructure;
using Pedidos.Aplicacion;
using Pedidos.Infraestructura.Cache;
using Pedidos.Infraestructura.Mensajeria;
using Pedidos.Infraestructura.Persistencia;
using Polly;
using Polly.Retry;
using StackExchange.Redis;

namespace Pedidos.Infraestructura;

/// <summary>Punto de entrada del módulo: es lo único que el host necesita conocer para usarlo.</summary>
public static class ModuloPedidos
{
    public static IServiceCollection AddModuloPedidos(this IServiceCollection services, IConfiguration configuration)
    {
        var cadenaOracle = ObtenerCadena(configuration, "Oracle");
        var cadenaRedis = ObtenerCadena(configuration, "Redis");
        var cadenaRabbitMq = ObtenerCadena(configuration, "RabbitMq");

        services.AddDbContext<PedidosDbContext>(options => options.UseOracle(
            cadenaOracle,
            // Evita sintaxis posterior a 19c, como los literales BOOLEAN de 23ai.
            oracle => oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19)));

        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(CrearOpcionesRedis(cadenaRedis)));
        services.AddSingleton<IListadoPedidosCache, ListadoPedidosCache>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IPedidosRepositorio, PedidosRepositorio>();
        services.AddScoped<CrearPedido>();
        services.AddScoped<ConfirmarPedido>();
        services.AddScoped<ListarPedidos>();

        services.AddSingleton(new ConectorRabbitMq(cadenaRabbitMq));
        services.AddHostedService<PublicadorOutbox>();
        services.AddHostedService<OrderCreatedConsumer>();

        return services;
    }

    /// <summary>
    /// Abre la conexión con Redis y aplica las migraciones pendientes. Migrar al iniciar es adecuado con una sola
    /// instancia; en producción sería un paso del despliegue.
    /// </summary>
    public static async Task InicializarPedidosAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        // Se resuelve aquí para que la primera solicitud no pague el costo de conectar.
        _ = services.GetRequiredService<IConnectionMultiplexer>();

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ModuloPedidos));
        await CrearEsperaOracle(logger).ExecuteAsync(
            async token =>
            {
                await using var scope = services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<PedidosDbContext>();
                await db.Database.MigrateAsync(token);
            },
            cancellationToken);
    }

    /// <summary>Oracle tarda en iniciar: se le espera al menos dos minutos antes de darse por vencido.</summary>
    private static ResiliencePipeline CrearEsperaOracle(ILogger logger) => new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder().Handle<Exception>(FallosOracle.EsNoDisponible),
            MaxRetryAttempts = 40,
            Delay = TimeSpan.FromSeconds(3),
            OnRetry = intento =>
            {
                logger.LogWarning(
                    "Oracle no está disponible: {Motivo}. Se reintentará en {Espera}",
                    intento.Outcome.Exception?.Message, intento.RetryDelay);
                return ValueTask.CompletedTask;
            }
        })
        .Build();

    private static string ObtenerCadena(IConfiguration configuration, string nombre) =>
        configuration.GetConnectionString(nombre)
            ?? throw new InvalidOperationException($"Falta la cadena de conexión 'ConnectionStrings:{nombre}'.");

    private static ConfigurationOptions CrearOpcionesRedis(string cadena)
    {
        var opciones = ConfigurationOptions.Parse(cadena);
        opciones.AbortOnConnectFail = false;              // La API inicia aunque Redis no esté; se reconecta sola.
        opciones.BacklogPolicy = BacklogPolicy.FailFast;  // Sin conexión falla al instante, en vez de encolar.
        opciones.ConnectTimeout = 2000;
        opciones.AsyncTimeout = 1000;
        return opciones;
    }
}
