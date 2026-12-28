using System.Text.Json;
using Pedidos.Contratos;

namespace Pedidos.Tests.Integracion;

[Collection(ColeccionIntegracion.Nombre)]
public sealed class MensajeriaTests(EntornoPruebas entorno)
{
    [Fact]
    public async Task UnEventoRepetido_NoVuelveAConfirmarElPedido()
    {
        var pedido = await entorno.CrearYEsperarConfirmacionAsync("Repetido");
        var confirmacion = await ObtenerConfirmacionAsync(pedido.Id);
        var version = await entorno.ObtenerVersionCacheAsync();

        await entorno.PublicarAsync(Serializar(pedido.Id));
        await entorno.EsperarVersionCacheAsync(version + 1);

        Assert.NotNull(confirmacion);
        Assert.Equal(confirmacion, await ObtenerConfirmacionAsync(pedido.Id));
    }

    [Fact]
    public async Task VariosEventosIgualesALaVez_ConfirmanSinTerminarEnLaDeadLetterQueue()
    {
        const int Copias = 5;
        var id = Guid.NewGuid();
        await entorno.EjecutarSqlAsync(
            """
            INSERT INTO PEDIDOS (ID, CLIENTE, TOTAL, ESTADO, FEC_CREACION)
            VALUES (:id, 'Simultáneo', 1, 'Pendiente', SYS_EXTRACT_UTC(SYSTIMESTAMP))
            """,
            ("id", id));
        var version = await entorno.ObtenerVersionCacheAsync();

        await Task.WhenAll(Enumerable.Range(0, Copias).Select(_ => entorno.PublicarAsync(Serializar(id))));
        await entorno.EsperarVersionCacheAsync(version + Copias);

        Assert.NotNull(await ObtenerConfirmacionAsync(id));
        Assert.Equal(0u, await entorno.ContarFallidosAsync());
    }

    [Fact]
    public async Task UnMensajeIlegible_VaALaDeadLetterQueueSinReintentos()
    {
        await entorno.PublicarAsync("{ilegible");

        // Límite menor que los 31 s que toman los reintentos.
        Assert.Equal("{ilegible", await entorno.EsperarFallidoAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task UnMensajeQueFallaRepetidamente_TerminaEnLaDeadLetterQueue()
    {
        var evento = Serializar(Guid.NewGuid()); // Ningún pedido tiene este id.

        await entorno.PublicarAsync(evento);

        Assert.Equal(evento, await entorno.EsperarFallidoAsync(TimeSpan.FromSeconds(60)));
    }

    private static string Serializar(Guid pedidoId) =>
        JsonSerializer.Serialize(new OrderCreated(pedidoId, DateTime.UtcNow));

    private Task<string?> ObtenerConfirmacionAsync(Guid id) =>
        entorno.ConsultarAsync<string>(
            "SELECT TO_CHAR(FEC_CONFIRMACION, 'YYYY-MM-DD HH24:MI:SS.FF6') FROM PEDIDOS WHERE ID = :id", ("id", id));
}
