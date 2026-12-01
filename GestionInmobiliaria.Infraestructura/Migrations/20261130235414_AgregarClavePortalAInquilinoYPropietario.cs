using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionInmobiliaria.Infraestructura.Migrations
{
    /// <inheritdoc />
    public partial class AgregarClavePortalAInquilinoYPropietario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClavePortal",
                table: "Propietarios",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IntentosFallidosClavePortal",
                table: "Propietarios",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ClavePortal",
                table: "Inquilinos",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IntentosFallidosClavePortal",
                table: "Inquilinos",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClavePortal",
                table: "Propietarios");

            migrationBuilder.DropColumn(
                name: "IntentosFallidosClavePortal",
                table: "Propietarios");

            migrationBuilder.DropColumn(
                name: "ClavePortal",
                table: "Inquilinos");

            migrationBuilder.DropColumn(
                name: "IntentosFallidosClavePortal",
                table: "Inquilinos");
        }
    }
}
