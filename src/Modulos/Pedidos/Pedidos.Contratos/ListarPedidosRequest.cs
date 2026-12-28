using System.ComponentModel.DataAnnotations;

namespace Pedidos.Contratos;

public sealed record ListarPedidosRequest
{
    public const int TamanoPaginaMaximo = 50;

    [Range(1, 1_000_000, ErrorMessage = "La página debe estar entre {1} y {2}.")]
    public int Pagina { get; init; } = 1;

    [Range(1, TamanoPaginaMaximo, ErrorMessage = "El tamaño de página debe estar entre {1} y {2}.")]
    public int TamanoPagina { get; init; } = 10;
}
