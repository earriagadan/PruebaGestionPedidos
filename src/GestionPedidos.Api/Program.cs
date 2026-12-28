using GestionPedidos.Api.Errores;
using Pedidos.Infraestructura;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddErroresUniformes();
builder.Services.AddModuloPedidos(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();

await app.Services.InicializarPedidosAsync(app.Lifetime.ApplicationStopping);
await app.RunAsync();
