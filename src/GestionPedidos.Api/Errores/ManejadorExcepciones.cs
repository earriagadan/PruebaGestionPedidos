using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Pedidos.Dominio;
using Pedidos.Infraestructura;

namespace GestionPedidos.Api.Errores;

/// <summary>Traduce las excepciones a ProblemDetails. El detalle técnico queda en el log, nunca en la respuesta.</summary>
internal sealed class ManejadorExcepciones(ILogger<ManejadorExcepciones> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problema = CrearProblema(httpContext, exception);

        httpContext.Response.StatusCode = problema.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(
            problema, problema.GetType(), options: null, RespuestaError.TipoContenido, cancellationToken);

        return true;
    }

    private ProblemDetails CrearProblema(HttpContext contexto, Exception excepcion)
    {
        if (excepcion is ReglaNegocioException regla)
        {
            logger.LogInformation("Solicitud rechazada en {Campo}: {Motivo}", regla.Campo, regla.Message);
            return RespuestaError.Validacion(
                contexto, new Dictionary<string, string[]> { [regla.Campo] = [regla.Message] });
        }

        if (FallosOracle.EsNoDisponible(excepcion))
        {
            logger.LogError(excepcion, "Oracle no está disponible");
            return RespuestaError.Fallo(
                contexto,
                StatusCodes.Status503ServiceUnavailable,
                "El servicio no está disponible temporalmente. Intenta nuevamente en unos minutos.");
        }

        logger.LogError(excepcion, "Error no controlado");
        return RespuestaError.Fallo(
            contexto, StatusCodes.Status500InternalServerError, "Ocurrió un error inesperado.");
    }
}
