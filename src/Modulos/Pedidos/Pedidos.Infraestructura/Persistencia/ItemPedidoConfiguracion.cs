using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pedidos.Dominio;

namespace Pedidos.Infraestructura.Persistencia;

internal sealed class ItemPedidoConfiguracion : IEntityTypeConfiguration<ItemPedido>
{
    public void Configure(EntityTypeBuilder<ItemPedido> builder)
    {
        builder.ToTable("PEDIDO_ITEMS", tabla =>
        {
            tabla.HasCheckConstraint("CK_ITEMS_CANTIDAD", "CANTIDAD > 0");
            tabla.HasCheckConstraint("CK_ITEMS_PRECIO", "PRECIO_UNITARIO > 0");
        });

        builder.HasKey(i => i.Id).HasName("PK_PEDIDO_ITEMS");

        builder.Property(i => i.Id).HasColumnName("ID").HasColumnType("RAW(16)").ValueGeneratedNever();
        builder.Property<Guid>("PedidoId").HasColumnName("PEDIDO_ID").HasColumnType("RAW(16)");
        builder.Property(i => i.Producto).HasColumnName("PRODUCTO")
            .HasColumnType($"VARCHAR2({ItemPedido.ProductoLargoMaximo} CHAR)").IsUnicode(false).IsRequired();
        builder.Property(i => i.Cantidad).HasColumnName("CANTIDAD").HasColumnType("NUMBER(9)");
        builder.Property(i => i.PrecioUnitario).HasColumnName("PRECIO_UNITARIO").HasColumnType("NUMBER(18,2)");
        builder.Ignore(i => i.Subtotal);

        builder.HasIndex("PedidoId").HasDatabaseName("IX_ITEMS_PEDIDO");
    }
}
