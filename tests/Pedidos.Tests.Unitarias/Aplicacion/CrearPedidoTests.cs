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
    private readonly CrearPedido _crearPedido;

    public CrearPedidoTests() =>
        _crearPedido = new CrearPedido(_repositorio, new RelojFijo(Ahora), NullLogger<CrearPedido>.Instance);

    [Fact]
    public async Task ConDatosValidos_GuardaElPedidoYDevuelveSuResumen()
    {
        var request = CrearRequest(new ItemPedidoRequest { Producto = "Teclado", Cantidad = 2, PrecioUnitario = 10m });

        var resumen = await _crearPedido.EjecutarAsync(request, CancellationToken.None);

        await _repositorio.Received(1).CrearAsync(
            Arg.Is<Pedido>(p => p.Id == resumen.Id && p.Total == 20m && p.Items.Count == 1),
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
        await _repositorio.DidNotReceiveWithAnyArgs().CrearAsync(default!, default);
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

    private static CrearPedidoRequest CrearRequest(params ItemPedidoRequest[] items) =>
        new() { Cliente = "Ana Pérez", Items = items, Total = 20m };
}
