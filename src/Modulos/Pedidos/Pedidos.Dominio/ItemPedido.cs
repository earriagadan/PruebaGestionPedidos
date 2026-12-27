namespace Pedidos.Dominio;

public sealed class ItemPedido
{
    public const int ProductoLargoMaximo = 200;
    public const int CantidadMaxima = 999_999_999;

    private ItemPedido(Guid id, string producto, int cantidad, decimal precioUnitario)
    {
        Id = id;
        Producto = producto;
        Cantidad = cantidad;
        PrecioUnitario = precioUnitario;
    }

    public Guid Id { get; private set; }

    public string Producto { get; private set; }

    public int Cantidad { get; private set; }

    public decimal PrecioUnitario { get; private set; }

    public decimal Subtotal => Cantidad * PrecioUnitario;

    public static ItemPedido Crear(string producto, int cantidad, decimal precioUnitario)
    {
        if (string.IsNullOrWhiteSpace(producto))
        {
            throw new ReglaNegocioException("producto", "El producto es obligatorio.");
        }

        var productoNormalizado = producto.Trim();
        if (productoNormalizado.Length > ProductoLargoMaximo)
        {
            throw new ReglaNegocioException("producto", $"El producto no puede superar los {ProductoLargoMaximo} caracteres.");
        }

        if (cantidad is <= 0 or > CantidadMaxima)
        {
            throw new ReglaNegocioException("cantidad", $"La cantidad debe estar entre 1 y {CantidadMaxima}.");
        }

        if (precioUnitario is <= 0 or > Monto.Maximo)
        {
            throw new ReglaNegocioException("precioUnitario", "El precio unitario debe ser mayor que cero y no superar el máximo permitido.");
        }

        if (Monto.TieneMasDeDosDecimales(precioUnitario))
        {
            throw new ReglaNegocioException("precioUnitario", "El precio unitario admite como máximo dos decimales.");
        }

        return new ItemPedido(Guid.NewGuid(), productoNormalizado, cantidad, precioUnitario);
    }
}
