using System.Globalization;

namespace Pedidos.Dominio;

public sealed class Pedido
{
    public const int ClienteLargoMaximo = 100;

    private readonly List<ItemPedido> _items = [];

    private Pedido(Guid id, string cliente, decimal total, DateTime fechaCreacion)
    {
        Id = id;
        Cliente = cliente;
        Total = total;
        FechaCreacion = fechaCreacion;
        Estado = EstadoPedido.Pendiente;
    }

    public Guid Id { get; private set; }

    public string Cliente { get; private set; }

    public decimal Total { get; private set; }

    public EstadoPedido Estado { get; private set; }

    /// <summary>Fecha de creación en UTC.</summary>
    public DateTime FechaCreacion { get; private set; }

    /// <summary>Fecha de confirmación en UTC; nula mientras el pedido está pendiente.</summary>
    public DateTime? FechaConfirmacion { get; private set; }

    public IReadOnlyCollection<ItemPedido> Items => _items;

    /// <summary>
    /// Crea un pedido pendiente. El total se calcula a partir de los ítems y se rechaza el pedido si no coincide
    /// con el informado: corregirlo en silencio ocultaría un error de quien lo envía.
    /// </summary>
    public static Pedido Crear(
        string cliente,
        IReadOnlyCollection<ItemPedido> items,
        decimal totalInformado,
        DateTime ahoraUtc)
    {
        if (string.IsNullOrWhiteSpace(cliente))
        {
            throw new ReglaNegocioException("cliente", "El cliente es obligatorio.");
        }

        var clienteNormalizado = cliente.Trim();
        if (clienteNormalizado.Length > ClienteLargoMaximo)
        {
            throw new ReglaNegocioException("cliente", $"El cliente no puede superar los {ClienteLargoMaximo} caracteres.");
        }

        if (items.Count == 0)
        {
            throw new ReglaNegocioException("items", "El pedido debe tener al menos un ítem.");
        }

        var total = CalcularTotal(items);
        if (total != totalInformado)
        {
            var totalEsperado = total.ToString("0.00", CultureInfo.InvariantCulture);
            throw new ReglaNegocioException("total", $"El total no coincide con la suma de los ítems ({totalEsperado}).");
        }

        var pedido = new Pedido(Guid.NewGuid(), clienteNormalizado, total, ahoraUtc);
        pedido._items.AddRange(items);
        return pedido;
    }

    /// <summary>
    /// Confirma el pedido. Devuelve <c>false</c>, sin modificar nada, si ya estaba confirmado; así, procesar dos
    /// veces el mismo evento no duplica el efecto.
    /// </summary>
    public bool Confirmar(DateTime ahoraUtc)
    {
        if (Estado == EstadoPedido.Confirmado)
        {
            return false;
        }

        Estado = EstadoPedido.Confirmado;
        FechaConfirmacion = ahoraUtc;
        return true;
    }

    private static decimal CalcularTotal(IReadOnlyCollection<ItemPedido> items)
    {
        var total = 0m;
        foreach (var item in items)
        {
            total += item.Subtotal;

            // Se revisa en cada paso para que la suma nunca llegue a desbordar decimal.
            if (total > Monto.Maximo)
            {
                throw new ReglaNegocioException("total", "El total del pedido supera el máximo permitido.");
            }
        }

        return total;
    }
}
