namespace Pedidos.Dominio;

/// <summary>Regla de negocio incumplida. <see cref="Campo"/> permite asociar el error al dato que lo causó.</summary>
public sealed class ReglaNegocioException(string campo, string mensaje) : Exception(mensaje)
{
    public string Campo { get; } = campo;
}
