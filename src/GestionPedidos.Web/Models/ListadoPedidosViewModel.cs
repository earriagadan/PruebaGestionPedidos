using Pedidos.Contratos;

namespace GestionPedidos.Web.Models;

public sealed record ListadoPedidosViewModel(PedidosPagina? Datos, string? Error);
