using Pedidos.Contratos;
using Pedidos.Dominio;

namespace Pedidos.Aplicacion;

public interface IPedidosRepositorio
{
    /// <summary>
    /// Guarda el pedido y su evento en la misma transacción: o quedan ambos o ninguno. El evento se publica después.
    /// </summary>
    Task CrearAsync(Pedido pedido, OrderCreated evento, CancellationToken cancellationToken);

    /// <summary>Devuelve el pedido sin sus ítems, o nulo si no existe.</summary>
    Task<Pedido?> ObtenerAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Guarda los cambios del pedido obtenido. Falla si otro proceso cambió su estado entre medio.</summary>
    Task GuardarCambiosAsync(CancellationToken cancellationToken);

    /// <summary>Devuelve una página ordenada del pedido más reciente al más antiguo.</summary>
    Task<PedidosPagina> ListarAsync(int pagina, int tamanoPagina, CancellationToken cancellationToken);
}
