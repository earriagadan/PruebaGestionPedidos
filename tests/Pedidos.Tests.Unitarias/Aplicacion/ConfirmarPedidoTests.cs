using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Pedidos.Aplicacion;
using Pedidos.Dominio;

namespace Pedidos.Tests.Unitarias.Aplicacion;

public class ConfirmarPedidoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 27, 15, 0, 0, TimeSpan.Zero);

    private readonly IPedidosRepositorio _repositorio = Substitute.For<IPedidosRepositorio>();
    private readonly IListadoPedidosCache _cache = Substitute.For<IListadoPedidosCache>();
    private readonly Pedido _pedido = Pedido.Crear(
        "Ana Pérez", [ItemPedido.Crear("Teclado", 2, 10m)], 20m, Ahora.UtcDateTime.AddMinutes(-1));
    private readonly ConfirmarPedido _confirmarPedido;

    public ConfirmarPedidoTests()
    {
        _repositorio.ObtenerAsync(_pedido.Id, Arg.Any<CancellationToken>()).Returns(_pedido);
        _confirmarPedido = new ConfirmarPedido(
            _repositorio, _cache, new RelojFijo(Ahora), NullLogger<ConfirmarPedido>.Instance);
    }

    [Fact]
    public async Task ConUnPedidoPendiente_LoConfirmaEInvalidaElListadoDespuesDeGuardar()
    {
        await _confirmarPedido.EjecutarAsync(_pedido.Id, CancellationToken.None);

        Assert.Equal(EstadoPedido.Confirmado, _pedido.Estado);
        Assert.Equal(Ahora.UtcDateTime, _pedido.FechaConfirmacion);
        Received.InOrder(() =>
        {
            _repositorio.GuardarCambiosAsync(Arg.Any<CancellationToken>());
            _cache.InvalidarAsync();
        });
    }

    [Fact]
    public async Task ConUnEventoRepetido_NoVuelveAGuardarPeroSiInvalida()
    {
        _pedido.Confirmar(Ahora.UtcDateTime.AddSeconds(-30));

        await _confirmarPedido.EjecutarAsync(_pedido.Id, CancellationToken.None);

        Assert.Equal(Ahora.UtcDateTime.AddSeconds(-30), _pedido.FechaConfirmacion);
        await _repositorio.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await _cache.Received(1).InvalidarAsync();
    }

    [Fact]
    public async Task SiElPedidoNoExiste_FallaParaQueElMensajeNoSePierda()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _confirmarPedido.EjecutarAsync(Guid.NewGuid(), CancellationToken.None));

        await _cache.DidNotReceive().InvalidarAsync();
    }
}
