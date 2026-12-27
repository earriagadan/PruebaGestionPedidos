using Pedidos.Infraestructura;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddModuloPedidos(builder.Configuration);

var app = builder.Build();

app.Run();
