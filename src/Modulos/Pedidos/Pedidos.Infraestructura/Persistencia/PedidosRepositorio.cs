using Microsoft.EntityFrameworkCore;
using Pedidos.Aplicacion;
using Pedidos.Contratos;
using Pedidos.Dominio;

namespace Pedidos.Infraestructura.Persistencia;

internal sealed class PedidosRepositorio(PedidosDbContext db) : IPedidosRepositorio
{
    public async Task CrearAsync(Pedido pedido, CancellationToken cancellationToken)
    {
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync(cancellationToken); // Pedido e ítems en una sola transacción.
    }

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
