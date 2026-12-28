using System.Text.Json;
using Pedidos.Contratos;

namespace Pedidos.Infraestructura.Persistencia;

/// <summary>
/// Evento guardado junto con el pedido, a la espera de publicarse. Evita perderlo si la aplicación o RabbitMQ caen
/// justo después de confirmar la transacción.
/// </summary>
internal sealed class OutboxMensaje
{
    private OutboxMensaje(Guid id, string tipo, string contenido, DateTime fechaCreacion)
    {
        Id = id;
        Tipo = tipo;
        Contenido = contenido;
        FechaCreacion = fechaCreacion;
    }

    /// <summary>Se envía como MessageId, para seguir el mensaje entre la base de datos, RabbitMQ y los logs.</summary>
    public Guid Id { get; private set; }

    public string Tipo { get; private set; }

    public string Contenido { get; private set; }

    public DateTime FechaCreacion { get; private set; }

    /// <summary>Nula mientras RabbitMQ no confirme que recibió el mensaje.</summary>
    public DateTime? FechaPublicacion { get; private set; }

    public static OutboxMensaje Desde(OrderCreated evento) =>
        new(Guid.NewGuid(), nameof(OrderCreated), JsonSerializer.Serialize(evento), evento.FechaCreacion);

    public void MarcarPublicado(DateTime ahoraUtc) => FechaPublicacion = ahoraUtc;
}
