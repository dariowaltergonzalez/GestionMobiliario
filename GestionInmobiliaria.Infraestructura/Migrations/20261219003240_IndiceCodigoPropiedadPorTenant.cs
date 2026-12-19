using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionInmobiliaria.Infraestructura.Migrations
{
    /// <inheritdoc />
    public partial class IndiceCodigoPropiedadPorTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Propiedades_Codigo",
                table: "Propiedades");

            migrationBuilder.CreateIndex(
                name: "IX_Propiedades_TenantId_Codigo",
                table: "Propiedades",
                columns: new[] { "TenantId", "Codigo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Propiedades_TenantId_Codigo",
                table: "Propiedades");

            migrationBuilder.CreateIndex(
                name: "IX_Propiedades_Codigo",
                table: "Propiedades",
                column: "Codigo",
                unique: true);
        }
    }
}
