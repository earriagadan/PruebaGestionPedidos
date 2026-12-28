using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Pedidos.Infraestructura.Persistencia;

internal sealed class OutboxMensajeConfiguracion : IEntityTypeConfiguration<OutboxMensaje>
{
    public void Configure(EntityTypeBuilder<OutboxMensaje> builder)
    {
        builder.ToTable("OUTBOX_MENSAJES");
        builder.HasKey(m => m.Id).HasName("PK_OUTBOX_MENSAJES");

        builder.Property(m => m.Id).HasColumnName("ID").HasColumnType("RAW(16)").ValueGeneratedNever();
        builder.Property(m => m.Tipo).HasColumnName("TIPO")
            .HasColumnType("VARCHAR2(100 CHAR)").IsUnicode(false).IsRequired();
        builder.Property(m => m.Contenido).HasColumnName("CONTENIDO")
            .HasColumnType("VARCHAR2(2000 CHAR)").IsUnicode(false).IsRequired();
        builder.Property(m => m.FechaCreacion).HasColumnName("FEC_CREACION")
            .HasColumnType("TIMESTAMP(6)").HasConversion<FechaUtcConverter>();
        builder.Property(m => m.FechaPublicacion).HasColumnName("FEC_PUBLICACION")
            .HasColumnType("TIMESTAMP(6)").HasConversion<FechaUtcConverter>();

        // Para buscar pendientes en orden. Oracle no indexa filas con todas las columnas nulas, pero FEC_CREACION
        // nunca lo es, así que las pendientes (FEC_PUBLICACION nula) sí quedan en el índice.
        builder.HasIndex(m => new { m.FechaPublicacion, m.FechaCreacion }).HasDatabaseName("IX_OUTBOX_PEND");
    }
}
