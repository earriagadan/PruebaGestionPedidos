using Pedidos.Contratos;

namespace Pedidos.Aplicacion;

public sealed class ListarPedidos(IPedidosRepositorio repositorio)
{
    public Task<PedidosPagina> EjecutarAsync(ListarPedidosRequest request, CancellationToken cancellationToken) =>
        repositorio.ListarAsync(request.Pagina, request.TamanoPagina, cancellationToken);
}
