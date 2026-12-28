namespace Pedidos.Contratos;

/// <summary>Evento: se creó un pedido. Lleva solo lo necesario para identificarlo, sin datos del cliente.</summary>
public sealed record OrderCreated(Guid PedidoId, DateTime FechaCreacion);
