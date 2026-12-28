using System.Net.Http.Json;
using GestionPedidos.Api.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Oracle.ManagedDataAccess.Client;
using Pedidos.Contratos;
using RabbitMQ.Client;
using StackExchange.Redis;
using Testcontainers.Oracle;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;

namespace Pedidos.Tests.Integracion;

[CollectionDefinition(Nombre)]
public sealed class ColeccionIntegracion : ICollectionFixture<EntornoPruebas>
{
    public const string Nombre = "Integracion";
}

/// <summary>
/// Inicia la API completa contra Oracle, Redis y RabbitMQ en contenedores propios, con puertos aleatorios: no usa ni
/// altera los datos del entorno de desarrollo. Se comparte entre todas las pruebas porque Oracle tarda en iniciar.
/// </summary>
public sealed class EntornoPruebas : IAsyncLifetime
{
    private const string Exchange = "pedidos.eventos";
    private const string RutaOrderCreated = "order.created";
    private const string ColaFallidos = "pedidos.confirmacion.dlq";

    private readonly OracleContainer _oracle = new OracleBuilder("gvenzl/oracle-xe:21-slim").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:3-management").Build();

    private WebApplicationFactory<PedidosController> _api = default!;
    private IConnection _conexionRabbitMq = default!;
    private IChannel _canal = default!;

    public HttpClient Http { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_oracle.StartAsync(), _redis.StartAsync(), _rabbitMq.StartAsync());

        _api = CrearApi(_redis.GetConnectionString());
        Http = _api.CreateClient();

        _conexionRabbitMq = await new ConnectionFactory { Uri = new Uri(_rabbitMq.GetConnectionString()) }
            .CreateConnectionAsync();
        _canal = await _conexionRabbitMq.CreateChannelAsync();
    }

    public async Task DisposeAsync()
    {
        if (_conexionRabbitMq is not null)
        {
            await _conexionRabbitMq.DisposeAsync();
        }

        if (_api is not null)
        {
            await _api.DisposeAsync();
        }

        await Task.WhenAll(
            _oracle.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask(), _rabbitMq.DisposeAsync().AsTask());
    }

    public WebApplicationFactory<PedidosController> CrearApi(string cadenaRedis) =>
        new WebApplicationFactory<PedidosController>().WithWebHostBuilder(host => host
            .UseSetting("ConnectionStrings:Oracle", _oracle.GetConnectionString())
            .UseSetting("ConnectionStrings:Redis", cadenaRedis)
            .UseSetting("ConnectionStrings:RabbitMq", _rabbitMq.GetConnectionString())
            .UseSetting("Logging:LogLevel:Default", "Warning")
            .UseSetting("Logging:LogLevel:Pedidos", "Warning"));

    public static CrearPedidoRequest PedidoValido(string cliente) => new()
    {
        Cliente = cliente,
        Items =
        [
            new ItemPedidoRequest { Producto = "Teclado", Cantidad = 2, PrecioUnitario = 10.50m },
            new ItemPedidoRequest { Producto = "Mouse", Cantidad = 1, PrecioUnitario = 5m }
        ],
        Total = 26m
    };

    public async Task<PedidoResumen> CrearPedidoAsync(string cliente)
    {
        var respuesta = await Http.PostAsJsonAsync("api/pedidos", PedidoValido(cliente));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<PedidoResumen>())!;
    }

    public async Task<PedidosPagina> ListarAsync(int pagina = 1, int tamanoPagina = 10) =>
        (await Http.GetFromJsonAsync<PedidosPagina>($"api/pedidos?pagina={pagina}&tamanoPagina={tamanoPagina}"))!;

    /// <summary>Cambia Oracle sin pasar por la API; así se distingue si un listado viene de Oracle o de Redis.</summary>
    public async Task EjecutarSqlAsync(string sql, params (string Nombre, object Valor)[] parametros)
    {
        await using var conexion = new OracleConnection(_oracle.GetConnectionString());
        await conexion.OpenAsync();
        await using var comando = CrearComando(conexion, sql, parametros);
        await comando.ExecuteNonQueryAsync();
    }

    public async Task<T?> ConsultarAsync<T>(string sql, params (string Nombre, object Valor)[] parametros)
    {
        await using var conexion = new OracleConnection(_oracle.GetConnectionString());
        await conexion.OpenAsync();
        await using var comando = CrearComando(conexion, sql, parametros);
        var valor = await comando.ExecuteScalarAsync();
        return valor is null or DBNull ? default : (T)Convert.ChangeType(valor, typeof(T));
    }

    public async Task PublicarAsync(string contenido) =>
        await _canal.BasicPublishAsync(Exchange, RutaOrderCreated, System.Text.Encoding.UTF8.GetBytes(contenido));

    /// <summary>Espera el siguiente mensaje de la dead-letter queue y lo retira.</summary>
    public async Task<string> EsperarFallidoAsync(TimeSpan limite)
    {
        BasicGetResult? mensaje = null;
        await EsperarAsync(
            async () => (mensaje = await _canal.BasicGetAsync(ColaFallidos, autoAck: true)) is not null,
            "un mensaje en la dead-letter queue",
            limite);
        return System.Text.Encoding.UTF8.GetString(mensaje!.Body.Span);
    }

    public async Task<uint> ContarFallidosAsync() => await _canal.MessageCountAsync(ColaFallidos);

    /// <summary>Cada invalidación incrementa la versión: permite saber cuándo terminó de procesarse un evento.</summary>
    public async Task<long> ObtenerVersionCacheAsync() =>
        (long?)await _api.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase()
            .StringGetAsync("pedidos:version") ?? 0;

    public Task EsperarVersionCacheAsync(long version) =>
        EsperarAsync(
            async () => await ObtenerVersionCacheAsync() >= version, $"la versión {version} de la caché");

    /// <summary>Crea un pedido y espera sus dos invalidaciones: al crearlo y al confirmarlo.</summary>
    public async Task<PedidoResumen> CrearYEsperarConfirmacionAsync(string cliente)
    {
        var version = await ObtenerVersionCacheAsync();
        var pedido = await CrearPedidoAsync(cliente);
        await EsperarVersionCacheAsync(version + 2);
        return pedido;
    }

    public static async Task EsperarAsync(Func<Task<bool>> condicion, string descripcion, TimeSpan? limite = null)
    {
        using var tiempo = new CancellationTokenSource(limite ?? TimeSpan.FromSeconds(15));
        while (!await condicion())
        {
            if (tiempo.IsCancellationRequested)
            {
                throw new TimeoutException($"Se agotó el tiempo esperando {descripcion}.");
            }

            await Task.Delay(100);
        }
    }

    private static OracleCommand CrearComando(
        OracleConnection conexion, string sql, (string Nombre, object Valor)[] parametros)
    {
        var comando = new OracleCommand(sql, conexion) { BindByName = true };
        foreach (var (nombre, valor) in parametros)
        {
            // Igual que en la aplicación, los identificadores se guardan como RAW(16).
            comando.Parameters.Add(new OracleParameter(nombre, valor is Guid id ? id.ToByteArray() : valor));
        }

        return comando;
    }
}
