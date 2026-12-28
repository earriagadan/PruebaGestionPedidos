using System.Net;
using System.Text.Json;

namespace Pedidos.Tests.Integracion;

[Collection(ColeccionIntegracion.Nombre)]
public sealed class SaludTests(EntornoPruebas entorno)
{
    [Fact]
    public async Task ConTodoDisponible_InformaCadaComponenteSano()
    {
        var (codigo, salud) = await ConsultarAsync(entorno.Http);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal("Healthy", salud.GetProperty("estado").GetString());
        Assert.Equal(
            ["api", "oracle", "redis", "rabbitmq"],
            salud.GetProperty("componentes").EnumerateObject().Select(c => c.Name));
    }

    [Fact]
    public async Task SinRedis_QuedaDegradadoPeroSigueRespondiendo200()
    {
        await using var api = entorno.CrearApi(cadenaRedis: "localhost:1");
        using var http = api.CreateClient();

        var (codigo, salud) = await ConsultarAsync(http);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal("Degraded", salud.GetProperty("estado").GetString());
        Assert.Equal("Degraded", salud.GetProperty("componentes").GetProperty("redis").GetString());
        Assert.Equal("Healthy", salud.GetProperty("componentes").GetProperty("oracle").GetString());
    }

    private static async Task<(HttpStatusCode Codigo, JsonElement Salud)> ConsultarAsync(HttpClient http)
    {
        var respuesta = await http.GetAsync("health");
        var contenido = await respuesta.Content.ReadAsStringAsync();
        return (respuesta.StatusCode, JsonSerializer.Deserialize<JsonElement>(contenido));
    }
}
