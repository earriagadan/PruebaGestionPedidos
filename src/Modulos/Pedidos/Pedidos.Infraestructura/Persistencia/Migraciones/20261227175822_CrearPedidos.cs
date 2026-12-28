using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pedidos.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class CrearPedidos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PEDIDOS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CLIENTE = table.Column<string>(type: "VARCHAR2(100 CHAR)", unicode: false, nullable: false),
                    TOTAL = table.Column<decimal>(type: "NUMBER(18,2)", nullable: false),
                    ESTADO = table.Column<string>(type: "VARCHAR2(20 CHAR)", unicode: false, nullable: false),
                    FEC_CREACION = table.Column<DateTime>(type: "TIMESTAMP(6)", nullable: false),
                    FEC_CONFIRMACION = table.Column<DateTime>(type: "TIMESTAMP(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PEDIDOS", x => x.ID);
                    table.CheckConstraint("CK_PEDIDOS_ESTADO", "ESTADO IN (''Pendiente'', ''Confirmado'')");
                    table.CheckConstraint("CK_PEDIDOS_TOTAL", "TOTAL > 0");
                });

            migrationBuilder.CreateTable(
                name: "PEDIDO_ITEMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRODUCTO = table.Column<string>(type: "VARCHAR2(200 CHAR)", unicode: false, nullable: false),
                    CANTIDAD = table.Column<int>(type: "NUMBER(9)", nullable: false),
                    PRECIO_UNITARIO = table.Column<decimal>(type: "NUMBER(18,2)", nullable: false),
                    PEDIDO_ID = table.Column<Guid>(type: "RAW(16)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PEDIDO_ITEMS", x => x.ID);
                    table.CheckConstraint("CK_ITEMS_CANTIDAD", "CANTIDAD > 0");
                    table.CheckConstraint("CK_ITEMS_PRECIO", "PRECIO_UNITARIO > 0");
                    table.ForeignKey(
                        name: "FK_ITEMS_PEDIDO",
                        column: x => x.PEDIDO_ID,
                        principalTable: "PEDIDOS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ITEMS_PEDIDO",
                table: "PEDIDO_ITEMS",
                column: "PEDIDO_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PEDIDOS_FECHA",
                table: "PEDIDOS",
                columns: new[] { "FEC_CREACION", "ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PEDIDO_ITEMS");

            migrationBuilder.DropTable(
                name: "PEDIDOS");
        }
    }
}
