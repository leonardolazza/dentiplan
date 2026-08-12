using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Migrations
{
    /// <inheritdoc />
    public partial class AddIndicesFechaPagoMesAviso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Presupuestos_mes_aviso",
                table: "Presupuestos",
                column: "mes_aviso");

            migrationBuilder.CreateIndex(
                name: "IX_Pagos_fecha_pago",
                table: "Pagos",
                column: "fecha_pago");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Presupuestos_mes_aviso",
                table: "Presupuestos");

            migrationBuilder.DropIndex(
                name: "IX_Pagos_fecha_pago",
                table: "Pagos");
        }
    }
}
