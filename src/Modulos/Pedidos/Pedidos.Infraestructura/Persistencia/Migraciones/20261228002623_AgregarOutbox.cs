using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pedidos.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class AgregarOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OUTBOX_MENSAJES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TIPO = table.Column<string>(type: "VARCHAR2(100 CHAR)", unicode: false, nullable: false),
                    CONTENIDO = table.Column<string>(type: "VARCHAR2(2000 CHAR)", unicode: false, nullable: false),
                    FEC_CREACION = table.Column<DateTime>(type: "TIMESTAMP(6)", nullable: false),
                    FEC_PUBLICACION = table.Column<DateTime>(type: "TIMESTAMP(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MENSAJES", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PEND",
                table: "OUTBOX_MENSAJES",
                columns: new[] { "FEC_PUBLICACION", "FEC_CREACION" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OUTBOX_MENSAJES");
        }
    }
}
