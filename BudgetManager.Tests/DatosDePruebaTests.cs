using System;
using System.Linq;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using BudgetManager.Models.Entities;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Datos de prueba para depurar la app (solo DEBUG): se cargan únicamente sobre una BD
    /// sin clientes, nunca pisan datos existentes y respetan las reglas de negocio.
    /// </summary>
    public class DatosDePruebaTests
    {
        private static readonly DateTime Hoy = new(2026, 11, 16);

        [Fact]
        public void CargarSiVacia_en_bd_vacia_inserta_clientes_presupuestos_pagos_cuotas_y_anotaciones()
        {
            using var db = new SqliteTestDatabase();
            using (var ctx = db.CreateContext())
            {
                DatosDePrueba.CargarSiVacia(ctx, Hoy).Should().BeTrue();
            }

            using var check = db.CreateContext();
            check.Clientes.Count().Should().BeGreaterThanOrEqualTo(10);
            check.Presupuestos.Count().Should().BeGreaterThanOrEqualTo(10);
            check.Pagos.Count().Should().BeGreaterThan(0);
            check.Cuotas.Count().Should().BeGreaterThan(0);
            check.Anotaciones.Count().Should().BeGreaterThan(0);
        }

        [Fact]
        public void CargarSiVacia_segunda_vez_no_duplica()
        {
            using var db = new SqliteTestDatabase();
            using (var ctx = db.CreateContext()) DatosDePrueba.CargarSiVacia(ctx, Hoy);
            int clientes;
            using (var ctx = db.CreateContext()) clientes = ctx.Clientes.Count();

            using (var ctx = db.CreateContext())
                DatosDePrueba.CargarSiVacia(ctx, Hoy).Should().BeFalse();

            using var check = db.CreateContext();
            check.Clientes.Count().Should().Be(clientes);
        }

        [Fact]
        public void CargarSiVacia_no_toca_bd_con_datos_aunque_esten_dados_de_baja()
        {
            using var db = new SqliteTestDatabase();
            using (var ctx = db.CreateContext())
            {
                ctx.Clientes.Add(new Cliente { Nombre = "Real", Contacto = "x", Dni = "1", Activo = false });
                ctx.SaveChanges();
            }

            using (var ctx = db.CreateContext())
                DatosDePrueba.CargarSiVacia(ctx, Hoy).Should().BeFalse();

            using var check = db.CreateContext();
            check.Clientes.IgnoreQueryFilters().Count().Should().Be(1);
            check.Presupuestos.IgnoreQueryFilters().Count().Should().Be(0);
        }

        [Fact]
        public void Datos_cargados_respetan_reglas_de_negocio_y_cubren_casos_de_uso()
        {
            using var db = new SqliteTestDatabase();
            using (var ctx = db.CreateContext()) DatosDePrueba.CargarSiVacia(ctx, Hoy);

            using var check = db.CreateContext();
            var clientes = check.Clientes.ToList();
            clientes.Should().OnlyContain(c => c.Nombre != "" && c.Contacto != "" && !string.IsNullOrEmpty(c.Dni));
            clientes.Select(c => c.Dni).Should().OnlyHaveUniqueItems();

            var presupuestos = check.Presupuestos.Include(p => p.Pagos).ToList();
            presupuestos.Should().OnlyContain(p => p.MontoTotal > 0 && p.MesAviso >= 1 && p.MesAviso <= 12
                                                   && p.Descripcion != "" && p.ValidezDias > 0);

            // Nunca se paga más que el total.
            presupuestos.Should().OnlyContain(p => p.Pagos.Sum(x => x.MontoPagado) <= p.MontoTotal);
            // Hay deudores, saldados y sin ningún pago.
            presupuestos.Should().Contain(p => p.Pagos.Sum(x => x.MontoPagado) == p.MontoTotal);
            presupuestos.Should().Contain(p => p.Pagos.Count == 0);
            presupuestos.Should().Contain(p => p.Pagos.Count > 0 && p.Pagos.Sum(x => x.MontoPagado) < p.MontoTotal);
            // Deudores con aviso en el mes actual (alertas) y pagos este mes (reporte de ingresos).
            presupuestos.Should().Contain(p => p.MesAviso == Hoy.Month && p.Pagos.Sum(x => x.MontoPagado) < p.MontoTotal);
            check.Pagos.ToList().Should().Contain(p => p.FechaPago.Year == Hoy.Year && p.FechaPago.Month == Hoy.Month);
            check.Pagos.ToList().Should().OnlyContain(p => p.FechaPago <= Hoy.AddDays(1));
        }
    }
}
