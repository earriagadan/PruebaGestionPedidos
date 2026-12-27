using Microsoft.AspNetCore.Mvc;
using Pedidos.Aplicacion;
using Pedidos.Contratos;

namespace GestionPedidos.Api.Controllers;

[ApiController]
[Route("api/pedidos")]
public sealed class PedidosController(CrearPedido crearPedido, ListarPedidos listarPedidos) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<PedidoResumen>> Crear(
        CrearPedidoRequest request, CancellationToken cancellationToken)
    {
        var pedido = await crearPedido.EjecutarAsync(request, cancellationToken);

        // Sin cabecera Location: el alcance no incluye un endpoint de detalle al que apuntar.
        return StatusCode(StatusCodes.Status201Created, pedido);
    }

    [HttpGet]
    public async Task<ActionResult<PedidosPagina>> Listar(
        [FromQuery] ListarPedidosRequest request, CancellationToken cancellationToken) =>
        await listarPedidos.EjecutarAsync(request, cancellationToken);
}
