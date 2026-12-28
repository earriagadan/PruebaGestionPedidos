using RabbitMQ.Client;

namespace Pedidos.Infraestructura.Mensajeria;

/// <summary>Abre conexiones con RabbitMQ y declara la topología: exchange, cola y dead-letter queue.</summary>
internal sealed class ConectorRabbitMq(string cadena)
{
    public const string Exchange = "pedidos.eventos";
    public const string RutaOrderCreated = "order.created";
    public const string Cola = "pedidos.confirmacion";

    private const string ExchangeFallidos = "pedidos.dlx";
    private const string ColaFallidos = "pedidos.confirmacion.dlq";

    /// <summary>
    /// La topología se declara en cada conexión: es idempotente y permite que publicador y consumidor inicien en
    /// cualquier orden, incluso contra un RabbitMQ recién creado.
    /// </summary>
    public async Task<IConnection> ConectarAsync(string nombre, CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(cadena),
            ClientProvidedName = nombre,

            // Reconecta cada servicio en segundo plano: así hay un solo mecanismo, que cubre también el primer intento.
            AutomaticRecoveryEnabled = false
        };

        var conexion = await factory.CreateConnectionAsync(cancellationToken);
        try
        {
            await DeclararTopologiaAsync(conexion, cancellationToken);
            return conexion;
        }
        catch
        {
            await conexion.DisposeAsync();
            throw;
        }
    }

    private static async Task DeclararTopologiaAsync(IConnection conexion, CancellationToken cancellationToken)
    {
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: cancellationToken);

        await canal.ExchangeDeclareAsync(
            ExchangeFallidos, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await canal.QueueDeclareAsync(
            ColaFallidos, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await canal.QueueBindAsync(ColaFallidos, ExchangeFallidos, Cola, cancellationToken: cancellationToken);

        await canal.ExchangeDeclareAsync(
            Exchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await canal.QueueDeclareAsync(
            Cola,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = ExchangeFallidos,
                ["x-dead-letter-routing-key"] = Cola // Identifica en la DLQ de qué cola vino el mensaje.
            },
            cancellationToken: cancellationToken);
        await canal.QueueBindAsync(Cola, Exchange, RutaOrderCreated, cancellationToken: cancellationToken);
    }
}
