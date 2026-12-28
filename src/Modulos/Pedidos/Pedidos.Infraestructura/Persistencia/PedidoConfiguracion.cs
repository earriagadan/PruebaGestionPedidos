using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pedidos.Dominio;

namespace Pedidos.Infraestructura.Persistencia;

internal sealed class PedidoConfiguracion : IEntityTypeConfiguration<Pedido>
{
    public void Configure(EntityTypeBuilder<Pedido> builder)
    {
        builder.ToTable("PEDIDOS", tabla =>
        {
            tabla.HasCheckConstraint("CK_PEDIDOS_TOTAL", "TOTAL > 0");

            // Comillas duplicadas: el proveedor ejecuta el CREATE TABLE con EXECUTE IMMEDIATE y no las escapa.
            tabla.HasCheckConstraint("CK_PEDIDOS_ESTADO", "ESTADO IN (''Pendiente'', ''Confirmado'')");
        });

        builder.HasKey(p => p.Id).HasName("PK_PEDIDOS");

        // El dominio genera el id: así un reintento choca con la clave en vez de duplicar el pedido.
        builder.Property(p => p.Id).HasColumnName("ID").HasColumnType("RAW(16)").ValueGeneratedNever();
        builder.Property(p => p.Cliente).HasColumnName("CLIENTE")
            .HasColumnType($"VARCHAR2({Pedido.ClienteLargoMaximo} CHAR)").IsUnicode(false).IsRequired();
        builder.Property(p => p.Total).HasColumnName("TOTAL").HasColumnType("NUMBER(18,2)");
        // Token de concurrencia: si dos procesos confirman a la vez, solo uno logra guardar.
        builder.Property(p => p.Estado).HasColumnName("ESTADO")
            .HasColumnType("VARCHAR2(20 CHAR)").IsUnicode(false).HasConversion<string>().IsConcurrencyToken();
        builder.Property(p => p.FechaCreacion).HasColumnName("FEC_CREACION")
            .HasColumnType("TIMESTAMP(6)").HasConversion<FechaUtcConverter>();
        builder.Property(p => p.FechaConfirmacion).HasColumnName("FEC_CONFIRMACION")
            .HasColumnType("TIMESTAMP(6)").HasConversion<FechaUtcConverter>();

        // Mismas columnas que el ORDER BY del listado; el id desempata pedidos creados en el mismo instante.
        builder.HasIndex(p => new { p.FechaCreacion, p.Id }).HasDatabaseName("IX_PEDIDOS_FECHA");

        builder.HasMany(p => p.Items).WithOne()
            .HasForeignKey("PedidoId").HasConstraintName("FK_ITEMS_PEDIDO")
            .IsRequired().OnDelete(DeleteBehavior.Cascade);
    }
}
