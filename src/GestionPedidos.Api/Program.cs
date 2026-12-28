using GestionPedidos.Api.Errores;
using GestionPedidos.Api.Salud;
using Pedidos.Infraestructura;
using Pedidos.Infraestructura.Salud;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddErroresUniformes();
builder.Services.AddModuloPedidos(builder.Configuration);
builder.Services.AddHealthChecks().AddApi().AddPedidos();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();
app.MapSalud();

await app.Services.InicializarPedidosAsync(app.Lifetime.ApplicationStopping);
await app.RunAsync();
