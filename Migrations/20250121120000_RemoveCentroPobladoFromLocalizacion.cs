using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AppPrediosDemo.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCentroPobladoFromLocalizacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Eliminar el índice de CodigoCentroPoblado
            migrationBuilder.DropIndex(
                name: "IDX_Localizacion_CodigoCentroPoblado",
                schema: "Postulacion",
                table: "Localizacion");

            // Eliminar las columnas de Centro Poblado
            migrationBuilder.DropColumn(
                name: "CodigoCentroPoblado",
                schema: "Postulacion",
                table: "Localizacion");

            migrationBuilder.DropColumn(
                name: "NombreCentroPoblado",
                schema: "Postulacion",
                table: "Localizacion");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Restaurar las columnas (para rollback)
            migrationBuilder.AddColumn<int>(
                name: "CodigoCentroPoblado",
                schema: "Postulacion",
                table: "Localizacion",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NombreCentroPoblado",
                schema: "Postulacion",
                table: "Localizacion",
                type: "varchar(100)",
                unicode: false,
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            // Restaurar el índice
            migrationBuilder.CreateIndex(
                name: "IDX_Localizacion_CodigoCentroPoblado",
                schema: "Postulacion",
                table: "Localizacion",
                column: "CodigoCentroPoblado");
        }
    }
}

