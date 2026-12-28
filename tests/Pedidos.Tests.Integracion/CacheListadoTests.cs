using System.Net.Http.Json;
using Pedidos.Contratos;

namespace Pedidos.Tests.Integracion;

[Collection(ColeccionIntegracion.Nombre)]
public sealed class CacheListadoTests(EntornoPruebas entorno)
{
    [Fact]
    public async Task ElSegundoListado_SaleDeRedisHastaQueSeCreaOtroPedido()
    {
        var pedido = await entorno.CrearYEsperarConfirmacionAsync("Original");
        await entorno.ListarAsync();
        await entorno.EjecutarSqlAsync(
            "UPDATE PEDIDOS SET CLIENTE = 'Modificado' WHERE ID = :id", ("id", pedido.Id));

        var desdeRedis = await entorno.ListarAsync();
        await entorno.CrearYEsperarConfirmacionAsync("Otro");
        var trasInvalidar = await entorno.ListarAsync();

        Assert.Equal("Original", desdeRedis.Items.Single(p => p.Id == pedido.Id).Cliente);
        Assert.Equal("Modificado", trasInvalidar.Items.Single(p => p.Id == pedido.Id).Cliente);
    }

    [Fact]
    public async Task SinRedis_ElPedidoSeCreaSeConfirmaYSeListaDesdeOracle()
    {
        await using var api = entorno.CrearApi(cadenaRedis: "localhost:1"); // Puerto en el que nadie responde.
        using var http = api.CreateClient();

        var respuesta = await http.PostAsJsonAsync("api/pedidos", EntornoPruebas.PedidoValido("Sin Redis"));
        respuesta.EnsureSuccessStatusCode();
        var creado = await respuesta.Content.ReadFromJsonAsync<PedidoResumen>();

        // Sin caché, cada consulta llega a Oracle y muestra el estado real.
        await EntornoPruebas.EsperarAsync(
            async () => (await http.GetFromJsonAsync<PedidosPagina>("api/pedidos"))!.Items
                .Any(p => p.Id == creado!.Id && p.Estado == "Confirmado"),
            "que el pedido aparezca confirmado");
    }
}
