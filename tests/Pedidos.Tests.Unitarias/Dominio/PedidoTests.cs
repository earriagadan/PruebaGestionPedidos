using System.Globalization;
using Pedidos.Dominio;

namespace Pedidos.Tests.Unitarias.Dominio;

public class PedidoTests
{
    private static readonly DateTime Ahora = new(2026, 12, 27, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Crear_ConDatosValidos_QuedaPendienteConElTotalDeSusItems()
    {
        ItemPedido[] items = [ItemPedido.Crear("Teclado", 2, 19.99m), ItemPedido.Crear("Mouse", 1, 10.50m)];

        var pedido = Pedido.Crear("  Ana Pérez ", items, 50.48m, Ahora);

        Assert.NotEqual(Guid.Empty, pedido.Id);
        Assert.Equal("Ana Pérez", pedido.Cliente);
        Assert.Equal(50.48m, pedido.Total);
        Assert.Equal(EstadoPedido.Pendiente, pedido.Estado);
        Assert.Equal(Ahora, pedido.FechaCreacion);
        Assert.Null(pedido.FechaConfirmacion);
        Assert.Equal(2, pedido.Items.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_SinCliente_SeRechaza(string? cliente)
    {
        var error = Assert.Throws<ReglaNegocioException>(() => Pedido.Crear(cliente!, [UnItem()], 10m, Ahora));

        Assert.Equal("cliente", error.Campo);
    }

    [Fact]
    public void Crear_ConClienteDemasiadoLargo_SeRechaza()
    {
        var cliente = new string('a', Pedido.ClienteLargoMaximo + 1);

        var error = Assert.Throws<ReglaNegocioException>(() => Pedido.Crear(cliente, [UnItem()], 10m, Ahora));

        Assert.Equal("cliente", error.Campo);
    }

    [Fact]
    public void Crear_SinItems_SeRechaza()
    {
        var error = Assert.Throws<ReglaNegocioException>(() => Pedido.Crear("Ana", [], 0m, Ahora));

        Assert.Equal("items", error.Campo);
    }

    [Theory]
    [InlineData("9.99")]
    [InlineData("10.01")]
    [InlineData("0")]
    public void Crear_ConTotalDistintoALaSuma_SeRechaza(string totalInformado)
    {
        var total = decimal.Parse(totalInformado, CultureInfo.InvariantCulture);

        var error = Assert.Throws<ReglaNegocioException>(() => Pedido.Crear("Ana", [UnItem()], total, Ahora));

        Assert.Equal("total", error.Campo);
        Assert.Contains("10.00", error.Message);
    }

    [Fact]
    public void Crear_ConTotalSobreElMaximo_SeRechaza()
    {
        ItemPedido[] items = [ItemPedido.Crear("Servidor", ItemPedido.CantidadMaxima, 9_999_999_999_999_999.99m)];

        var error = Assert.Throws<ReglaNegocioException>(() => Pedido.Crear("Ana", items, 1m, Ahora));

        Assert.Equal("total", error.Campo);
    }

    [Fact]
    public void Confirmar_PedidoPendiente_CambiaElEstadoYRegistraLaFecha()
    {
        var pedido = Pedido.Crear("Ana", [UnItem()], 10m, Ahora);

        var cambio = pedido.Confirmar(Ahora.AddSeconds(5));

        Assert.True(cambio);
        Assert.Equal(EstadoPedido.Confirmado, pedido.Estado);
        Assert.Equal(Ahora.AddSeconds(5), pedido.FechaConfirmacion);
    }

    [Fact]
    public void Confirmar_DosVeces_NoRepiteElEfecto()
    {
        var pedido = Pedido.Crear("Ana", [UnItem()], 10m, Ahora);
        pedido.Confirmar(Ahora.AddSeconds(5));

        var cambio = pedido.Confirmar(Ahora.AddSeconds(60));

        Assert.False(cambio);
        Assert.Equal(EstadoPedido.Confirmado, pedido.Estado);
        Assert.Equal(Ahora.AddSeconds(5), pedido.FechaConfirmacion);
    }

    private static ItemPedido UnItem() => ItemPedido.Crear("Teclado", 1, 10m);
}
