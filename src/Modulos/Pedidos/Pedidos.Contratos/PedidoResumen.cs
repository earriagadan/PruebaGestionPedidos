namespace Pedidos.Contratos;

public sealed record PedidoResumen(
    Guid Id,
    string Cliente,
    int CantidadItems,
    decimal Total,
    string Estado,
    DateTime FechaCreacion);
