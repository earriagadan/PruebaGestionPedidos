using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace GestionPedidos.Api.Errores;

/// <summary>Construye los cuerpos de error, para que validación, reglas de negocio y fallos compartan formato.</summary>
internal static class RespuestaError
{
    public const string TipoContenido = "application/problem+json";

    public static ValidationProblemDetails Validacion(HttpContext contexto, IDictionary<string, string[]> errores) =>
        ConTraza(contexto, new ValidationProblemDetails(errores)
        {
            Title = "La solicitud no es válida.",
            Status = StatusCodes.Status400BadRequest
        });

    public static ProblemDetails Fallo(HttpContext contexto, int estado, string titulo) =>
        ConTraza(contexto, new ProblemDetails { Title = titulo, Status = estado });

    public static void AgregarTraza(HttpContext contexto, ProblemDetails problema) =>
        problema.Extensions["traceId"] = Activity.Current?.Id ?? contexto.TraceIdentifier;

    private static T ConTraza<T>(HttpContext contexto, T problema) where T : ProblemDetails
    {
        AgregarTraza(contexto, problema);
        return problema;
    }
}
