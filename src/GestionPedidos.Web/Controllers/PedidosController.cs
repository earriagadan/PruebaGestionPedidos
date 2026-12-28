using GestionPedidos.Web.Api;
using GestionPedidos.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace GestionPedidos.Web.Controllers;

/// <summary>El mismo listado de la vista Blazor, en MVC tradicional: solo lectura y generado en el servidor.</summary>
[Route("mvc/pedidos")]
public sealed class PedidosController(PedidosApiCliente api) : Controller
{
    private const int TamanoPagina = 10;

    [HttpGet]
    public async Task<IActionResult> Index(int pagina = 1, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid || pagina < 1)
        {
            return RedirectToAction(nameof(Index), new { pagina = 1 });
        }

        try
        {
            var datos = await api.ListarAsync(pagina, TamanoPagina, cancellationToken);
            return View(new ListadoPedidosViewModel(datos, Error: null));
        }
        catch (PedidosApiException ex)
        {
            Response.StatusCode = StatusCodes.Status502BadGateway;
            return View(new ListadoPedidosViewModel(Datos: null, ex.Message));
        }
    }
}
