using Microsoft.Extensions.Logging;
using Pedidos.Contratos;
using Pedidos.Dominio;

namespace Pedidos.Aplicacion;

public sealed class CrearPedido(
    IPedidosRepositorio repositorio,
    IListadoPedidosCache cache,
    TimeProvider reloj,
    ILogger<CrearPedido> logger)
{
    public async Task<PedidoResumen> EjecutarAsync(CrearPedidoRequest request, CancellationToken cancellationToken)
    {
        var items = request.Items.Select(CrearItem).ToList();
        var pedido = Pedido.Crear(request.Cliente, items, request.Total, reloj.GetUtcNow().UtcDateTime);

        await repositorio.CrearAsync(
            pedido, new OrderCreated(pedido.Id, pedido.FechaCreacion), cancellationToken);

        logger.LogInformation(
            "Pedido {PedidoId} creado con {CantidadItems} ítems y total {Total}",
            pedido.Id, pedido.Items.Count, pedido.Total);

        await cache.InvalidarAsync();

        return new PedidoResumen(
            pedido.Id,
            pedido.Cliente,
            pedido.Items.Count,
            pedido.Total,
            pedido.Estado.ToString(),
            pedido.FechaCreacion);
    }

    private static ItemPedido CrearItem(ItemPedidoRequest? item, int indice)
    {
        // JSON admite [null] aunque el tipo no sea anulable.
        if (item is null)
        {
            throw new ReglaNegocioException($"items[{indice}]", "El ítem es obligatorio.");
        }

        try
        {
            return ItemPedido.Crear(item.Producto, item.Cantidad, item.PrecioUnitario);
        }
        catch (ReglaNegocioException ex)
        {
            // Agrega la posición para que el cliente sepa qué ítem corregir.
            throw new ReglaNegocioException($"items[{indice}].{ex.Campo}", ex.Message);
        }
    }
}
