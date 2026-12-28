using System.ComponentModel.DataAnnotations;

namespace Pedidos.Contratos;

/// <summary>Datos para crear un pedido. Los atributos validan el formato; las reglas de negocio están en el dominio.</summary>
public sealed record CrearPedidoRequest
{
    [Required(ErrorMessage = "El cliente es obligatorio.")]
    [StringLength(100, ErrorMessage = "El cliente no puede superar los {1} caracteres.")]
    public string Cliente { get; init; } = string.Empty;

    [Required(ErrorMessage = "El pedido debe tener al menos un ítem.")]
    [MinLength(1, ErrorMessage = "El pedido debe tener al menos un ítem.")]
    public IReadOnlyList<ItemPedidoRequest> Items { get; init; } = [];

    /// <summary>Suma de cantidad por precio unitario de todos los ítems.</summary>
    public decimal Total { get; init; }
}

public sealed record ItemPedidoRequest
{
    [Required(ErrorMessage = "El producto es obligatorio.")]
    [StringLength(200, ErrorMessage = "El producto no puede superar los {1} caracteres.")]
    public string Producto { get; init; } = string.Empty;

    [Range(1, 999_999_999, ErrorMessage = "La cantidad debe estar entre {1} y {2}.")]
    public int Cantidad { get; init; }

    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true,
        ErrorMessage = "El precio unitario debe ser mayor que cero y no superar el máximo permitido.")]
    public decimal PrecioUnitario { get; init; }
}
