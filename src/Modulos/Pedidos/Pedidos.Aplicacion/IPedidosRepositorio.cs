using Pedidos.Contratos;
using Pedidos.Dominio;

namespace Pedidos.Aplicacion;

public interface IPedidosRepositorio
{
    Task CrearAsync(Pedido pedido, CancellationToken cancellationToken);

    /// <summary>Devuelve una página ordenada del pedido más reciente al más antiguo.</summary>
    Task<PedidosPagina> ListarAsync(int pagina, int tamanoPagina, CancellationToken cancellationToken);
}
