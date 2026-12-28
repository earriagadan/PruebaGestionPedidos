namespace GestionPedidos.Web.Api;

/// <summary>
/// Fallo al usar la API, con un mensaje apto para mostrar. <see cref="Errores"/> usa los nombres de campo de la API
/// (por ejemplo "items[0].cantidad") y está vacío si el problema no es de validación.
/// </summary>
public sealed class PedidosApiException(
    string mensaje,
    IDictionary<string, string[]>? errores = null,
    Exception? causa = null) : Exception(mensaje, causa)
{
    public IDictionary<string, string[]> Errores { get; } = errores ?? new Dictionary<string, string[]>();
}
