using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pedidos.Infraestructura.Persistencia;
using RabbitMQ.Client;

namespace Pedidos.Infraestructura.Mensajeria;

/// <summary>
/// Publica los eventos pendientes del outbox. Entrega "al menos una vez": si se cae entre publicar y marcar, el
/// evento se publica de nuevo, y por eso el consumidor es idempotente.
/// </summary>
internal sealed class PublicadorOutbox(
    ConectorRabbitMq conector,
    IServiceScopeFactory scopes,
    TimeProvider reloj,
    ILogger<PublicadorOutbox> logger) : BackgroundService
{
    private const int TamanoLote = 50;
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan EsperaTrasFallo = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublicarHastaFallarAsync(stoppingToken);
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Los eventos siguen en Oracle; no se pierde nada por esperar.
                logger.LogWarning(ex, "Publicación de eventos interrumpida; se reintentará en {Espera}", EsperaTrasFallo);
                await Task.Delay(EsperaTrasFallo, stoppingToken);
            }
        }
    }

    private async Task PublicarHastaFallarAsync(CancellationToken cancellationToken)
    {
        await using var conexion = await conector.ConectarAsync("pedidos-publicador", cancellationToken);

        // Con el seguimiento activo, BasicPublishAsync termina cuando RabbitMQ confirma el mensaje, o lanza si lo rechaza.
        await using var canal = await conexion.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        while (true)
        {
            var publicados = await PublicarLoteAsync(canal, cancellationToken);
            if (publicados < TamanoLote)
            {
                await Task.Delay(Intervalo, cancellationToken);
            }
        }
    }

    private async Task<int> PublicarLoteAsync(IChannel canal, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PedidosDbContext>();

        var pendientes = await db.Outbox
            .Where(m => m.FechaPublicacion == null)
            .OrderBy(m => m.FechaCreacion)
            .Take(TamanoLote)
            .ToListAsync(cancellationToken);

        foreach (var mensaje in pendientes)
        {
            var propiedades = new BasicProperties
            {
                MessageId = mensaje.Id.ToString(),
                Type = mensaje.Tipo,
                ContentType = "application/json",
                Persistent = true
            };

            // mandatory: si ninguna cola recibe el mensaje es un error, no una pérdida silenciosa.
            await canal.BasicPublishAsync(
                ConectorRabbitMq.Exchange,
                ConectorRabbitMq.RutaOrderCreated,
                mandatory: true,
                propiedades,
                Encoding.UTF8.GetBytes(mensaje.Contenido),
                cancellationToken);

            // Sin token: ya se publicó, y no marcarlo por un apagado causaría un duplicado evitable.
            mensaje.MarcarPublicado(reloj.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(CancellationToken.None);

            logger.LogInformation(
                "Evento {Tipo} {MensajeId} publicado: {Contenido}", mensaje.Tipo, mensaje.Id, mensaje.Contenido);
        }

        return pendientes.Count;
    }
}
