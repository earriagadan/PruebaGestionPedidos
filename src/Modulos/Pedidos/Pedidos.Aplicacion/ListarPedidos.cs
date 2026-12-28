using Pedidos.Contratos;

namespace Pedidos.Aplicacion;

public sealed class ListarPedidos(IPedidosRepositorio repositorio, IListadoPedidosCache cache)
{
    public Task<PedidosPagina> EjecutarAsync(ListarPedidosRequest request, CancellationToken cancellationToken) =>
        cache.ObtenerOCargarAsync(
            request.Pagina,
            request.TamanoPagina,
            token => repositorio.ListarAsync(request.Pagina, request.TamanoPagina, token),
            cancellationToken);
}
