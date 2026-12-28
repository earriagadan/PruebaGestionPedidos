using Microsoft.EntityFrameworkCore;
using Pedidos.Dominio;

namespace Pedidos.Infraestructura.Persistencia;

internal sealed class PedidosDbContext(DbContextOptions<PedidosDbContext> options) : DbContext(options)
{
    public DbSet<Pedido> Pedidos => Set<Pedido>();

    public DbSet<OutboxMensaje> Outbox => Set<OutboxMensaje>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PedidosDbContext).Assembly);
}
