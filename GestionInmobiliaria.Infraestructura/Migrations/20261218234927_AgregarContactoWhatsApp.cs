using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionInmobiliaria.Infraestructura.Migrations
{
    /// <inheritdoc />
    public partial class AgregarContactoWhatsApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContactosWhatsApp",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TelefonoUltimosDigitos = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    FechaUltimoContacto = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContactosWhatsApp", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContactosWhatsApp_TelefonoUltimosDigitos",
                table: "ContactosWhatsApp",
                column: "TelefonoUltimosDigitos",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContactosWhatsApp");
        }
    }
}
