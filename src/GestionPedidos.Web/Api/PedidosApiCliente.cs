using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Pedidos.Contratos;

namespace GestionPedidos.Web.Api;

/// <summary>Único acceso de la Web a los pedidos. Traduce cualquier fallo a <see cref="PedidosApiException"/>.</summary>
public sealed class PedidosApiCliente(HttpClient http, ILogger<PedidosApiCliente> logger)
{
    private const string Ruta = "api/pedidos";
    private const string SinConexion = "No se pudo conectar con el servicio de pedidos. Intenta nuevamente en unos minutos.";

    public Task<PedidosPagina> ListarAsync(int pagina, int tamanoPagina, CancellationToken cancellationToken) =>
        EnviarAsync<PedidosPagina>(
            token => http.GetAsync($"{Ruta}?pagina={pagina}&tamanoPagina={tamanoPagina}", token),
            "El servicio de pedidos no respondió. Intenta nuevamente.",
            cancellationToken);

    /// <summary>
    /// No se reintenta: si la respuesta se pierde, el pedido pudo quedar creado y un reintento lo duplicaría.
    /// </summary>
    public Task<PedidoResumen> CrearAsync(CrearPedidoRequest request, CancellationToken cancellationToken) =>
        EnviarAsync<PedidoResumen>(
            token => http.PostAsJsonAsync(Ruta, request, token),
            "No recibimos respuesta y el pedido pudo quedar creado. Revisa el listado antes de volver a intentarlo.",
            cancellationToken);

    private async Task<T> EnviarAsync<T>(
        Func<CancellationToken, Task<HttpResponseMessage>> enviar,
        string mensajeSinRespuesta,
        CancellationToken cancellationToken)
    {
        try
        {
            using var respuesta = await enviar(cancellationToken);
            if (!respuesta.IsSuccessStatusCode)
            {
                throw await LeerErrorAsync(respuesta, cancellationToken);
            }

            return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken)
                ?? throw new JsonException("La respuesta está vacía.");
        }
        catch (HttpRequestException ex) when (
            ex.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
        {
            logger.LogWarning(ex, "No se pudo conectar con la API de pedidos");
            throw new PedidosApiException(SinConexion, causa: ex);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or IOException or JsonException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)) // Tiempo agotado.
        {
            logger.LogWarning(ex, "La API de pedidos no entregó una respuesta utilizable");
            throw new PedidosApiException(mensajeSinRespuesta, causa: ex);
        }
    }

    private async Task<PedidosApiException> LeerErrorAsync(
        HttpResponseMessage respuesta, CancellationToken cancellationToken)
    {
        HttpValidationProblemDetails? problema = null;
        try
        {
            problema = await respuesta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(cancellationToken);
        }
        catch (JsonException)
        {
            // Un intermediario puede responder con otro formato; se usa el mensaje general.
        }

        logger.LogWarning("La API de pedidos respondió {Estado}: {Titulo}", (int)respuesta.StatusCode, problema?.Title);
        return new PedidosApiException(problema?.Title ?? "Ocurrió un error inesperado.", problema?.Errors);
    }
}
