using Pedidos.Contratos;

namespace Pedidos.Aplicacion;

/// <summary>Caché del listado. Nunca hace fallar la operación: si no está disponible, se usa el origen.</summary>
public interface IListadoPedidosCache
{
    Task<PedidosPagina> ObtenerOCargarAsync(
        int pagina,
        int tamanoPagina,
        Func<CancellationToken, Task<PedidosPagina>> cargar,
        CancellationToken cancellationToken);

    /// <summary>
    /// Invalida todas las páginas. No recibe un token de cancelación porque se ejecuta después de guardar: debe
    /// completarse aunque quien hizo la solicitud se haya desconectado.
    /// </summary>
    Task InvalidarAsync();
}
