using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionInmobiliaria.Infraestructura.Migrations
{
    /// <inheritdoc />
    public partial class IndiceCodigoContratoPorTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Contratos_Codigo",
                table: "Contratos");

            migrationBuilder.CreateIndex(
                name: "IX_Contratos_TenantId_Codigo",
                table: "Contratos",
                columns: new[] { "TenantId", "Codigo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Contratos_TenantId_Codigo",
                table: "Contratos");

            migrationBuilder.CreateIndex(
                name: "IX_Contratos_Codigo",
                table: "Contratos",
                column: "Codigo",
                unique: true);
        }
    }
}
