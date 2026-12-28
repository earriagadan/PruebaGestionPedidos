using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Pedidos.Aplicacion;
using Pedidos.Contratos;
using Pedidos.Dominio;

namespace Pedidos.Tests.Unitarias.Aplicacion;

public class CrearPedidoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 27, 15, 0, 0, TimeSpan.Zero);

    private readonly IPedidosRepositorio _repositorio = Substitute.For<IPedidosRepositorio>();
    private readonly IListadoPedidosCache _cache = Substitute.For<IListadoPedidosCache>();
    private readonly CrearPedido _crearPedido;

    public CrearPedidoTests() =>
        _crearPedido = new CrearPedido(
            _repositorio, _cache, new RelojFijo(Ahora), NullLogger<CrearPedido>.Instance);

    [Fact]
    public async Task ConDatosValidos_GuardaElPedidoConSuEventoYDevuelveElResumen()
    {
        var request = CrearRequest(new ItemPedidoRequest { Producto = "Teclado", Cantidad = 2, PrecioUnitario = 10m });

        var resumen = await _crearPedido.EjecutarAsync(request, CancellationToken.None);

        await _repositorio.Received(1).CrearAsync(
            Arg.Is<Pedido>(p => p.Id == resumen.Id && p.Total == 20m && p.Items.Count == 1),
            Arg.Is<OrderCreated>(e => e.PedidoId == resumen.Id && e.FechaCreacion == Ahora.UtcDateTime),
            Arg.Any<CancellationToken>());
        Assert.Equal("Pendiente", resumen.Estado);
        Assert.Equal(1, resumen.CantidadItems);
        Assert.Equal(Ahora.UtcDateTime, resumen.FechaCreacion);
    }

    [Fact]
    public async Task ConTotalIncorrecto_NoGuardaNada()
    {
        var request = CrearRequest(new ItemPedidoRequest { Producto = "Teclado", Cantidad = 1, PrecioUnitario = 10m });

        var error = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => _crearPedido.EjecutarAsync(request, CancellationToken.None));

        Assert.Equal("total", error.Campo);
        await _repositorio.DidNotReceiveWithAnyArgs().CrearAsync(default!, default!, default);
        await _cache.DidNotReceive().InvalidarAsync();
    }

    [Fact]
    public async Task ConUnItemInvalido_IndicaSuPosicion()
    {
        var request = CrearRequest(
            new ItemPedidoRequest { Producto = "Teclado", Cantidad = 1, PrecioUnitario = 10m },
            new ItemPedidoRequest { Producto = "Mouse", Cantidad = 1, PrecioUnitario = 10.001m });

        var error = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => _crearPedido.EjecutarAsync(request, CancellationToken.None));

        Assert.Equal("items[1].precioUnitario", error.Campo);
    }

    [Fact]
    public async Task ConUnItemNulo_SeRechazaSinErrorInesperado()
    {
        var error = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => _crearPedido.EjecutarAsync(CrearRequest([null!]), CancellationToken.None));

        Assert.Equal("items[0]", error.Campo);
    }

    [Fact]
    public async Task ConDatosValidos_InvalidaElListadoDespuesDeGuardar()
    {
        var request = CrearRequest(new ItemPedidoRequest { Producto = "Teclado", Cantidad = 2, PrecioUnitario = 10m });

        await _crearPedido.EjecutarAsync(request, CancellationToken.None);

        Received.InOrder(() =>
        {
            _repositorio.CrearAsync(Arg.Any<Pedido>(), Arg.Any<OrderCreated>(), Arg.Any<CancellationToken>());
            _cache.InvalidarAsync();
        });
    }

    [Fact]
    public async Task SiNoSePuedeGuardar_NoInvalidaElListado()
    {
        _repositorio.CrearAsync(Arg.Any<Pedido>(), Arg.Any<OrderCreated>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Sin conexión")));
        var request = CrearRequest(new ItemPedidoRequest { Producto = "Teclado", Cantidad = 2, PrecioUnitario = 10m });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _crearPedido.EjecutarAsync(request, CancellationToken.None));

        await _cache.DidNotReceive().InvalidarAsync();
    }

    private static CrearPedidoRequest CrearRequest(params ItemPedidoRequest[] items) =>
        new() { Cliente = "Ana Pérez", Items = items, Total = 20m };
}
