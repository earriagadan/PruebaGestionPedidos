using Microsoft.EntityFrameworkCore;
using Pedidos.Aplicacion;
using Pedidos.Contratos;
using Pedidos.Dominio;

namespace Pedidos.Infraestructura.Persistencia;

internal sealed class PedidosRepositorio(PedidosDbContext db) : IPedidosRepositorio
{
    public async Task CrearAsync(Pedido pedido, OrderCreated evento, CancellationToken cancellationToken)
    {
        db.Pedidos.Add(pedido);
        db.Outbox.Add(OutboxMensaje.Desde(evento));
        await db.SaveChangesAsync(cancellationToken); // Pedido, ítems y evento en una sola transacción.
    }

    public Task<Pedido?> ObtenerAsync(Guid id, CancellationToken cancellationToken) =>
        db.Pedidos.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task GuardarCambiosAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<PedidosPagina> ListarAsync(int pagina, int tamanoPagina, CancellationToken cancellationToken)
    {
        var totalRegistros = await db.Pedidos.CountAsync(cancellationToken);

        var items = await db.Pedidos
            .AsNoTracking()
            .OrderByDescending(p => p.FechaCreacion)
            .ThenByDescending(p => p.Id)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .Select(p => new PedidoResumen(
                p.Id, p.Cliente, p.Items.Count, p.Total, p.Estado.ToString(), p.FechaCreacion))
            .ToListAsync(cancellationToken);

        return new PedidosPagina(items, pagina, tamanoPagina, totalRegistros);
    }
}
