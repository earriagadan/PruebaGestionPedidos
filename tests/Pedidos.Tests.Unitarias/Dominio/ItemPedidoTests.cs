using System.Globalization;
using Pedidos.Dominio;

namespace Pedidos.Tests.Unitarias.Dominio;

public class ItemPedidoTests
{
    [Fact]
    public void Crear_ConDatosValidos_CalculaElSubtotalSinPerderPrecision()
    {
        var item = ItemPedido.Crear(" Cable ", 3, 0.10m);

        Assert.Equal("Cable", item.Producto);
        Assert.Equal(0.30m, item.Subtotal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_SinProducto_SeRechaza(string? producto)
    {
        var error = Assert.Throws<ReglaNegocioException>(() => ItemPedido.Crear(producto!, 1, 10m));

        Assert.Equal("producto", error.Campo);
    }

    [Fact]
    public void Crear_ConProductoDemasiadoLargo_SeRechaza()
    {
        var producto = new string('a', ItemPedido.ProductoLargoMaximo + 1);

        var error = Assert.Throws<ReglaNegocioException>(() => ItemPedido.Crear(producto, 1, 10m));

        Assert.Equal("producto", error.Campo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(ItemPedido.CantidadMaxima + 1)]
    public void Crear_ConCantidadFueraDeRango_SeRechaza(int cantidad)
    {
        var error = Assert.Throws<ReglaNegocioException>(() => ItemPedido.Crear("Teclado", cantidad, 10m));

        Assert.Equal("cantidad", error.Campo);
    }

    // Los atributos no admiten decimal; se usa texto para no pasar por punto flotante.
    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("10.001")]
    [InlineData("10000000000000000")]
    public void Crear_ConPrecioInvalido_SeRechaza(string precio)
    {
        var valor = decimal.Parse(precio, CultureInfo.InvariantCulture);

        var error = Assert.Throws<ReglaNegocioException>(() => ItemPedido.Crear("Teclado", 1, valor));

        Assert.Equal("precioUnitario", error.Campo);
    }
}
