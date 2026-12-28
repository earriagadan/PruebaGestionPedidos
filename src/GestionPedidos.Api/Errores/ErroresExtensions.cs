using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace GestionPedidos.Api.Errores;

internal static class ErroresExtensions
{
    private const string FormatoInvalido = "El valor no tiene un formato válido.";

    public static IMvcBuilder AddErroresUniformes(this IMvcBuilder mvc)
    {
        mvc.Services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = contexto =>
                RespuestaError.AgregarTraza(contexto.HttpContext, contexto.ProblemDetails));
        mvc.Services.AddExceptionHandler<ManejadorExcepciones>();

        mvc.AddMvcOptions(options =>
        {
            // Los errores nombran los campos como aparecen en el JSON: "items[0].cantidad".
            options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
            options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((_, _) => FormatoInvalido);
        });

        mvc.ConfigureApiBehaviorOptions(options =>
            options.InvalidModelStateResponseFactory = contexto =>
                new BadRequestObjectResult(
                    RespuestaError.Validacion(contexto.HttpContext, ObtenerErrores(contexto.ModelState)))
                {
                    ContentTypes = { RespuestaError.TipoContenido }
                });

        return mvc;
    }

    private static Dictionary<string, string[]> ObtenerErrores(ModelStateDictionary modelo)
    {
        // Un JSON ilegible deja la ruta con prefijo "$" y un mensaje con tipos internos de .NET: se reemplaza.
        var erroresJson = modelo
            .Where(e => e.Value!.Errors.Count > 0 && (e.Key.Length == 0 || e.Key[0] == '$'))
            .ToDictionary(e => NombrarCampo(e.Key), _ => new[] { FormatoInvalido });

        return erroresJson.Count > 0
            ? erroresJson
            : modelo
                .Where(e => e.Value!.Errors.Count > 0)
                .ToDictionary(
                    e => JsonNamingPolicy.CamelCase.ConvertName(e.Key), // Los parámetros de la URL llegan como "Pagina".
                    e => e.Value!.Errors.Select(error => error.ErrorMessage).ToArray());
    }

    private static string NombrarCampo(string ruta)
    {
        var campo = ruta.TrimStart('$').TrimStart('.');
        return campo.Length == 0 ? "solicitud" : campo;
    }
}
