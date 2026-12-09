using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Migrations
{
    /// <summary>
    /// Anotaciones: tipo de nota, nota fijada como alerta y fecha de última edición.
    /// Todos los valores por defecto son constantes (SQLite no admite ADD COLUMN con un default
    /// no constante): las notas existentes quedan como "General", sin alerta y nunca editadas.
    /// </summary>
    public partial class AddTipoAlertaEdicionAnotaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "tipo",
                table: "Anotaciones",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "General");

            migrationBuilder.AddColumn<bool>(
                name: "es_alerta",
                table: "Anotaciones",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "fecha_modificacion",
                table: "Anotaciones",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "fecha_modificacion", table: "Anotaciones");
            migrationBuilder.DropColumn(name: "es_alerta", table: "Anotaciones");
            migrationBuilder.DropColumn(name: "tipo", table: "Anotaciones");
        }
    }
}
