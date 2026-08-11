using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Clientes",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    nombre = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    contacto = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    dni = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    activo = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clientes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Anotaciones",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    id_cliente = table.Column<int>(type: "INTEGER", nullable: false),
                    anotacion = table.Column<string>(type: "TEXT", nullable: false),
                    fecha_registro = table.Column<DateTime>(type: "TEXT", nullable: false),
                    activo = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Anotaciones", x => x.id);
                    table.ForeignKey(
                        name: "FK_Anotaciones_Clientes_id_cliente",
                        column: x => x.id_cliente,
                        principalTable: "Clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Presupuestos",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    id_cliente = table.Column<int>(type: "INTEGER", nullable: false),
                    descripcion = table.Column<string>(type: "TEXT", nullable: false),
                    monto_total = table.Column<decimal>(type: "TEXT", nullable: false),
                    mes_aviso = table.Column<int>(type: "INTEGER", nullable: false),
                    tratamiento = table.Column<string>(type: "TEXT", maxLength: 150, nullable: true),
                    estado = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    doctor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    validez_dias = table.Column<int>(type: "INTEGER", nullable: true, defaultValue: 15),
                    activo = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Presupuestos", x => x.id);
                    table.ForeignKey(
                        name: "FK_Presupuestos_Clientes_id_cliente",
                        column: x => x.id_cliente,
                        principalTable: "Clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Cuotas",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    id_presupuesto = table.Column<int>(type: "INTEGER", nullable: false),
                    concepto = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    fecha_limite = table.Column<DateTime>(type: "datetime", nullable: true),
                    monto = table.Column<decimal>(type: "TEXT", nullable: false),
                    modalidad = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    activo = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cuotas", x => x.id);
                    table.ForeignKey(
                        name: "FK_Cuotas_Presupuestos_id_presupuesto",
                        column: x => x.id_presupuesto,
                        principalTable: "Presupuestos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Pagos",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    id_presupuesto = table.Column<int>(type: "INTEGER", nullable: false),
                    monto_pagado = table.Column<decimal>(type: "TEXT", nullable: false),
                    fecha_pago = table.Column<DateTime>(type: "TEXT", nullable: false),
                    activo = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pagos", x => x.id);
                    table.ForeignKey(
                        name: "FK_Pagos_Presupuestos_id_presupuesto",
                        column: x => x.id_presupuesto,
                        principalTable: "Presupuestos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Anotaciones_id_cliente",
                table: "Anotaciones",
                column: "id_cliente");

            migrationBuilder.CreateIndex(
                name: "IX_Cuotas_id_presupuesto",
                table: "Cuotas",
                column: "id_presupuesto");

            migrationBuilder.CreateIndex(
                name: "IX_Pagos_id_presupuesto",
                table: "Pagos",
                column: "id_presupuesto");

            migrationBuilder.CreateIndex(
                name: "IX_Presupuestos_id_cliente",
                table: "Presupuestos",
                column: "id_cliente");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Anotaciones");

            migrationBuilder.DropTable(
                name: "Cuotas");

            migrationBuilder.DropTable(
                name: "Pagos");

            migrationBuilder.DropTable(
                name: "Presupuestos");

            migrationBuilder.DropTable(
                name: "Clientes");
        }
    }
}
