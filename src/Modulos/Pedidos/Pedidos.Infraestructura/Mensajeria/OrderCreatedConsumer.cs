using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pedidos.Aplicacion;
using Pedidos.Contratos;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace Pedidos.Infraestructura.Mensajeria;

/// <summary>
/// Confirma los pedidos al recibir OrderCreated. Solo hace ack después de guardar, así que una caída a medio
/// procesar devuelve el mensaje a la cola. Si falla repetidamente, lo envía a la dead-letter queue.
/// </summary>
internal sealed class OrderCreatedConsumer : BackgroundService
{
    // Evita que un mensaje en reintento detenga a los demás.
    private const ushort MensajesEnParalelo = 5;
    private static readonly TimeSpan EsperaTrasFallo = TimeSpan.FromSeconds(5);

    private readonly ConectorRabbitMq _conector;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<OrderCreatedConsumer> _logger;
    private readonly ResiliencePipeline _reintentos;

    public OrderCreatedConsumer(
        ConectorRabbitMq conector,
        IServiceScopeFactory scopes,
        ILogger<OrderCreatedConsumer> logger)
    {
        _conector = conector;
        _scopes = scopes;
        _logger = logger;
        _reintentos = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                // Esperas de 1, 2, 4, 8 y 16 segundos: absorben una caída breve de Oracle.
                MaxRetryAttempts = 5,
                Delay = TimeSpan.FromSeconds(1),
                BackoffType = DelayBackoffType.Exponential,
                OnRetry = intento =>
                {
                    logger.LogWarning(
                        intento.Outcome.Exception,
                        "Falló el intento {Intento} de confirmar el pedido {PedidoId}; se reintentará en {Espera}",
                        intento.AttemptNumber + 1, intento.Context.OperationKey, intento.RetryDelay);
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumirHastaFallarAsync(stoppingToken);
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Consumo de eventos interrumpido; se reintentará en {Espera}", EsperaTrasFallo);
                await Task.Delay(EsperaTrasFallo, stoppingToken);
            }
        }
    }

    private async Task ConsumirHastaFallarAsync(CancellationToken cancellationToken)
    {
        await using var conexion = await _conector.ConectarAsync("pedidos-consumidor", cancellationToken);
        await using var canal = await conexion.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: false,
                publisherConfirmationTrackingEnabled: false,
                consumerDispatchConcurrency: MensajesEnParalelo),
            cancellationToken);
        await canal.BasicQosAsync(0, prefetchCount: MensajesEnParalelo, global: false, cancellationToken);

        var interrupcion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.ReceivedAsync += (_, entrega) => ProcesarAsync(canal, entrega, cancellationToken);
        consumidor.ShutdownAsync += (_, motivo) =>
        {
            interrupcion.TrySetException(new InvalidOperationException($"Se cerró el canal: {motivo.ReplyText}"));
            return Task.CompletedTask;
        };
        consumidor.UnregisteredAsync += (_, _) =>
        {
            interrupcion.TrySetException(new InvalidOperationException("RabbitMQ canceló el consumidor."));
            return Task.CompletedTask;
        };

        await canal.BasicConsumeAsync(ConectorRabbitMq.Cola, autoAck: false, consumidor, cancellationToken);
        _logger.LogInformation("Consumiendo eventos de {Cola}", ConectorRabbitMq.Cola);

        await interrupcion.Task.WaitAsync(cancellationToken);
    }

    private async Task ProcesarAsync(IChannel canal, BasicDeliverEventArgs entrega, CancellationToken cancellationToken)
    {
        var mensajeId = entrega.BasicProperties.MessageId;
        bool procesado;
        try
        {
            procesado = await IntentarConfirmarAsync(mensajeId, entrega.Body, cancellationToken);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            return; // Apagado: sin ack ni nack, RabbitMQ lo vuelve a entregar.
        }

        try
        {
            if (procesado)
            {
                await canal.BasicAckAsync(entrega.DeliveryTag, multiple: false, CancellationToken.None);
            }
            else
            {
                await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);
            }
        }
        catch (Exception ex) when (ex is OperationInterruptedException or ObjectDisposedException)
        {
            _logger.LogWarning(ex, "Se perdió la conexión antes de responder por {MensajeId}; volverá a entregarse", mensajeId);
        }
    }

    /// <summary>Devuelve <c>false</c> si el mensaje debe ir a la dead-letter queue.</summary>
    private async Task<bool> IntentarConfirmarAsync(
        string? mensajeId, ReadOnlyMemory<byte> contenido, CancellationToken cancellationToken)
    {
        if (Leer(contenido) is not { } evento)
        {
            // Reintentar no lo volvería legible.
            _logger.LogError("Evento {MensajeId} ilegible; se envía a la dead-letter queue", mensajeId);
            return false;
        }

        _logger.LogInformation("Evento {MensajeId} recibido para el pedido {PedidoId}", mensajeId, evento.PedidoId);

        // El contexto lleva el id del pedido hasta el log de cada reintento.
        var contexto = ResilienceContextPool.Shared.Get(evento.PedidoId.ToString(), cancellationToken);
        try
        {
            await _reintentos.ExecuteAsync(
                async ctx =>
                {
                    // Un DbContext nuevo por intento, para no arrastrar el estado del que falló.
                    await using var scope = _scopes.CreateAsyncScope();
                    var confirmar = scope.ServiceProvider.GetRequiredService<ConfirmarPedido>();
                    await confirmar.EjecutarAsync(evento.PedidoId, ctx.CancellationToken);
                },
                contexto);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(
                ex, "No se pudo procesar el evento {MensajeId} del pedido {PedidoId}; se envía a la dead-letter queue",
                mensajeId, evento.PedidoId);
            return false;
        }
        finally
        {
            ResilienceContextPool.Shared.Return(contexto);
        }
    }

    private static OrderCreated? Leer(ReadOnlyMemory<byte> contenido)
    {
        try
        {
            var evento = JsonSerializer.Deserialize<OrderCreated>(contenido.Span);
            return evento?.PedidoId == Guid.Empty ? null : evento;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
