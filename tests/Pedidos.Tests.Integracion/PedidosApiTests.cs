using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Pedidos.Contratos;

namespace Pedidos.Tests.Integracion;

[Collection(ColeccionIntegracion.Nombre)]
public sealed class PedidosApiTests(EntornoPruebas entorno)
{
    [Fact]
    public async Task UnPedidoCreado_ApareceEnElListadoYTerminaConfirmado()
    {
        var version = await entorno.ObtenerVersionCacheAsync();
        var respuesta = await entorno.Http.PostAsJsonAsync("api/pedidos", EntornoPruebas.PedidoValido("José Ñandú"));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var creado = (await respuesta.Content.ReadFromJsonAsync<PedidoResumen>())!;
        Assert.Equal("Pendiente", creado.Estado);

        await entorno.EsperarVersionCacheAsync(version + 2);
        var listado = await entorno.ListarAsync();

        var pedido = Assert.Single(listado.Items, p => p.Id == creado.Id);
        Assert.Equal("José Ñandú", pedido.Cliente);
        Assert.Equal(2, pedido.CantidadItems);
        Assert.Equal(26m, pedido.Total);
        Assert.Equal("Confirmado", pedido.Estado);
    }

    [Fact]
    public async Task SinClienteNiItems_Responde400ConElErrorDeCadaCampo()
    {
        var problema = await CrearInvalidoAsync(new CrearPedidoRequest());

        Assert.Contains("cliente", problema.Errors.Keys);
        Assert.Contains("items", problema.Errors.Keys);
    }

    [Fact]
    public async Task ConTotalIncorrecto_Responde400YNoGuardaElPedido()
    {
        var problema = await CrearInvalidoAsync(EntornoPruebas.PedidoValido("Total incorrecto") with { Total = 1m });

        Assert.Contains("total", problema.Errors.Keys);
        Assert.Equal(0, await entorno.ConsultarAsync<int>(
            "SELECT COUNT(*) FROM PEDIDOS WHERE CLIENTE = :cliente", ("cliente", "Total incorrecto")));
    }

    [Fact]
    public async Task ElListado_SePaginaDelMasRecienteAlMasAntiguo()
    {
        var primero = await entorno.CrearYEsperarConfirmacionAsync("Página 1");
        var segundo = await entorno.CrearYEsperarConfirmacionAsync("Página 2");
        var tercero = await entorno.CrearYEsperarConfirmacionAsync("Página 3");

        var pagina1 = await entorno.ListarAsync(pagina: 1, tamanoPagina: 2);
        var pagina2 = await entorno.ListarAsync(pagina: 2, tamanoPagina: 2);

        Assert.Equal([tercero.Id, segundo.Id], pagina1.Items.Select(p => p.Id));
        Assert.Equal(primero.Id, pagina2.Items[0].Id);
        Assert.Equal(pagina1.TotalRegistros, pagina2.TotalRegistros);
    }

    [Theory]
    [InlineData("pagina=0", "pagina")]
    [InlineData("tamanoPagina=51", "tamanoPagina")]
    public async Task ConPaginacionFueraDeRango_Responde400(string consulta, string campo)
    {
        var respuesta = await entorno.Http.GetAsync($"api/pedidos?{consulta}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.Contains(campo, problema!.Errors.Keys);
    }

    private async Task<HttpValidationProblemDetails> CrearInvalidoAsync(CrearPedidoRequest request)
    {
        var respuesta = await entorno.Http.PostAsJsonAsync("api/pedidos", request);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        return (await respuesta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>())!;
    }
}
