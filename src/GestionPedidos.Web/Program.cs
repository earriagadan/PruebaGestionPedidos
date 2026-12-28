using GestionPedidos.Web.Api;
using GestionPedidos.Web.Components;

var builder = WebApplication.CreateBuilder(args);

var urlApi = builder.Configuration["Api:Url"]
    ?? throw new InvalidOperationException("Falta la dirección de la API en 'Api:Url'.");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient<PedidosApiCliente>(http =>
{
    http.BaseAddress = new Uri(urlApi);
    http.Timeout = TimeSpan.FromSeconds(15);
});

var app = builder.Build();

app.UseRequestLocalization("es"); // Formato de montos y fechas igual en cualquier servidor.
app.UseStaticFiles();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.MapControllers();

app.Run();
