namespace Pedidos.Contratos;

public sealed record PedidosPagina(
    IReadOnlyList<PedidoResumen> Items,
    int Pagina,
    int TamanoPagina,
    int TotalRegistros)
{
    public int TotalPaginas => (int)Math.Ceiling(TotalRegistros / (double)TamanoPagina);
}
