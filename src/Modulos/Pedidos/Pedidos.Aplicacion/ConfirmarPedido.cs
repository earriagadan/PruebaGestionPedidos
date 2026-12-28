using Microsoft.Extensions.Logging;

namespace Pedidos.Aplicacion;

/// <summary>Reacciona a OrderCreated. Es idempotente: repetir el mismo evento no cambia el resultado.</summary>
public sealed class ConfirmarPedido(
    IPedidosRepositorio repositorio,
    IListadoPedidosCache cache,
    TimeProvider reloj,
    ILogger<ConfirmarPedido> logger)
{
    public async Task EjecutarAsync(Guid pedidoId, CancellationToken cancellationToken)
    {
        var pedido = await repositorio.ObtenerAsync(pedidoId, cancellationToken)
            ?? throw new InvalidOperationException($"No existe el pedido {pedidoId}.");

        if (pedido.Confirmar(reloj.GetUtcNow().UtcDateTime))
        {
            await repositorio.GuardarCambiosAsync(cancellationToken);
            logger.LogInformation("Pedido {PedidoId} confirmado", pedidoId);
        }
        else
        {
            logger.LogInformation("Pedido {PedidoId} ya estaba confirmado; se ignora el evento repetido", pedidoId);
        }

        // También ante un duplicado: el proceso pudo detenerse antes, entre guardar e invalidar.
        await cache.InvalidarAsync();
    }
}
