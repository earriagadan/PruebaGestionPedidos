using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Pedidos.Infraestructura.Persistencia;

/// <summary>TIMESTAMP no guarda zona horaria: al leer se marca la fecha como UTC, que es como se guardó.</summary>
internal sealed class FechaUtcConverter()
    : ValueConverter<DateTime, DateTime>(fecha => fecha, fecha => DateTime.SpecifyKind(fecha, DateTimeKind.Utc));
