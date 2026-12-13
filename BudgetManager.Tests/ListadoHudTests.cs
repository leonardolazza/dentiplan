using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using BudgetManager.Coordinadores;
using BudgetManager.Models.DTOs;
using BudgetManager.Services;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Listado principal y panel de vencimientos: avance de pago, próxima cuota, descripción en
    /// una línea, cuotas por cobrar de los próximos días y atajos de teclado.
    /// </summary>
    public class ListadoHudTests
    {
        private static readonly DateTime Hoy = new(2026, 12, 8);

        /// <summary>Plan de Ana: seña 121.711,20 hoy y 3 cuotas mensuales de 60.855,60.</summary>
        private static PresupuestoDetalleDto Ana(decimal pagado, DateTime? primera = null) => new()
        {
            Id = 4, IdCliente = 4, Cliente = "Ana Gomez", MontoTotal = 304278m, TotalPagado = pagado,
            Descripcion = "• 03.02 - Tratamiento multirradicular (dos conductos) (235.084,00)\n" +
                          "• 05.02 - Consulta preventiva periódica. Cepillado previo y aplicación de flúor (69.194,00)",
            Cuotas = new List<CuotaResumenDto>
            {
                new() { FechaLimite = (primera ?? Hoy), Monto = 121711.20m },
                new() { FechaLimite = (primera ?? Hoy).AddMonths(1), Monto = 60855.60m },
                new() { FechaLimite = (primera ?? Hoy).AddMonths(2), Monto = 60855.60m },
                new() { FechaLimite = (primera ?? Hoy).AddMonths(3), Monto = 60855.60m },
            }
        };

        // ---------- Avance de pago ----------

        [Fact]
        public void Porcentaje_pagado_redondea_hacia_abajo_y_100_solo_si_esta_saldado()
        {
            PanelDelDia.PorcentajePagado(Ana(121711.20m)).Should().Be(40);
            PanelDelDia.PorcentajePagado(Ana(304277m)).Should().Be(99, "falta $1: no se muestra 100 %");
            PanelDelDia.PorcentajePagado(Ana(304278m)).Should().Be(100);
            PanelDelDia.PorcentajePagado(Ana(400000m)).Should().Be(100, "pago de más");
            PanelDelDia.PorcentajePagado(new PresupuestoDetalleDto { MontoTotal = 0m }).Should().Be(0);
        }

        [Fact]
        public void Estado_de_cobro_para_colorear_la_barra()
        {
            PanelDelDia.CalcularEstadoCobro(Ana(0m, Hoy.AddDays(3)), Hoy).Should().Be(EstadoCobro.SinPagos);
            PanelDelDia.CalcularEstadoCobro(Ana(121711.20m), Hoy).Should().Be(EstadoCobro.AlDia);
            PanelDelDia.CalcularEstadoCobro(Ana(121711.20m, Hoy.AddMonths(-1).AddDays(-1)), Hoy)
                .Should().Be(EstadoCobro.Atrasado, "la cuota 1 venció y no se pagó");
            PanelDelDia.CalcularEstadoCobro(Ana(304278m), Hoy).Should().Be(EstadoCobro.Saldado);
        }

        // ---------- Próxima cuota ----------

        [Fact]
        public void Texto_de_la_proxima_cuota()
        {
            PanelDelDia.TextoProximaCuota(Ana(121711.20m), Hoy).Should().Be("08/01 · $ 60.855,60");
            PanelDelDia.TextoProximaCuota(Ana(0m), Hoy).Should().Be("Hoy · $ 121.711,20");
            PanelDelDia.TextoProximaCuota(Ana(121711.20m, new DateTime(2026, 11, 5)), Hoy)
                .Should().Be("⚠ Vencida 05/12 · $ 60.855,60");
            PanelDelDia.TextoProximaCuota(Ana(304278m), Hoy).Should().Be("✓ Saldado");
            PanelDelDia.TextoProximaCuota(new PresupuestoDetalleDto { MontoTotal = 500m }, Hoy).Should().Be("Sin plan de pagos");
        }

        [Fact]
        public void Sin_cuota_pendiente_se_ordena_al_final()
        {
            Ana(304278m).ProximaCuotaOrden.Should().Be(DateTime.MaxValue);
            Ana(121711.20m).ProximaCuotaOrden.Should().Be(Hoy.AddMonths(1));
        }

        // ---------- Descripción ----------

        [Fact]
        public void Descripcion_en_una_linea()
        {
            PanelDelDia.ResumirDescripcion(Ana(0m).Descripcion)
                .Should().Be("Tratamiento multirradicular (dos conductos) + 1 más");
            PanelDelDia.ResumirDescripcion("• 01.01 - Consulta (10.000,00)").Should().Be("Consulta");
            PanelDelDia.ResumirDescripcion("Extraccion simple").Should().Be("Extraccion simple");
            PanelDelDia.ResumirDescripcion("- Limpieza\n- Control a los 6 meses\n").Should().Be("Limpieza + 1 más");
            PanelDelDia.ResumirDescripcion("   ").Should().BeEmpty();
            PanelDelDia.ResumirDescripcion(null).Should().BeEmpty();
        }

        // ---------- Próximos vencimientos ----------

        [Fact]
        public void Proximos_vencimientos_primero_vencidas_y_solo_14_dias()
        {
            var listado = new[]
            {
                Ana(121711.20m, new DateTime(2026, 11, 20)),               // cuota 1 vence 20/12 (dentro de 14 días)
                new PresupuestoDetalleDto
                {
                    Id = 1, Cliente = "Leonardo", MontoTotal = 400000m, TotalPagado = 250000m,
                    Cuotas = new() { new() { FechaLimite = new DateTime(2026, 10, 1), Monto = 400000m } } // vencida
                },
                new PresupuestoDetalleDto
                {
                    Id = 5, Cliente = "Juan", MontoTotal = 500m,
                    Cuotas = new() { new() { FechaLimite = new DateTime(2027, 2, 1), Monto = 500m } }      // lejos: no entra
                },
            };

            var v = PanelDelDia.ProximosVencimientos(listado, Hoy);

            v.Select(x => x.Cliente).Should().Equal("Leonardo", "Ana Gomez");
            v[0].Vencida.Should().BeTrue();
            v[0].Monto.Should().Be(150000m);
            v[0].TextoFecha.Should().Be("Vencida 01/10");
            v[1].Fecha.Should().Be(new DateTime(2026, 12, 20));
            v[1].TextoMonto.Should().Be("$ 60.855,60");
            PanelDelDia.ContarVencimientos(listado, Hoy).Should().Be(2);
        }

        [Fact]
        public void Proximos_vencimientos_respeta_el_maximo()
        {
            var listado = Enumerable.Range(1, 10).Select(i => new PresupuestoDetalleDto
            {
                Id = i, Cliente = $"P{i:00}", MontoTotal = 100m,
                Cuotas = new() { new() { FechaLimite = Hoy.AddDays(i % 7), Monto = 100m } }
            }).ToList();

            PanelDelDia.ProximosVencimientos(listado, Hoy).Should().HaveCount(6);
            PanelDelDia.ContarVencimientos(listado, Hoy).Should().Be(10);
        }

        [Fact]
        public void Texto_de_fecha_del_vencimiento()
        {
            VencimientoProximoDto V(DateTime f) => new() { Fecha = f, Hoy = Hoy };
            V(Hoy).TextoFecha.Should().Be("Hoy");
            V(Hoy.AddDays(1)).TextoFecha.Should().Be("Mañana");
            V(Hoy.AddDays(-3)).TextoFecha.Should().Be("Vencida 05/12");

            var sabado = V(new DateTime(2026, 12, 12)).TextoFecha;
            sabado.Should().EndWith(" 12/12");
            char.IsUpper(sabado[0]).Should().BeTrue("el día va con mayúscula: 'Sáb 12/12'");
        }

        [Fact]
        public void El_resumen_del_encabezado_trae_los_vencimientos()
        {
            var r = PresupuestoCoordinator.CalcularResumenDashboard(new[] { Ana(121711.20m, new DateTime(2026, 11, 20)) }, 0m, Hoy);
            r.ProximosVencimientos.Should().ContainSingle(v => v.Cliente == "Ana Gomez");
            r.TotalProximosVencimientos.Should().Be(1);
        }

        // ---------- Atajos ----------

        [Theory]
        [InlineData(Key.N, ModifierKeys.Control, MainWindow.AccionAtajo.Nuevo)]
        [InlineData(Key.F, ModifierKeys.Control, MainWindow.AccionAtajo.Buscar)]
        [InlineData(Key.S, ModifierKeys.Control, MainWindow.AccionAtajo.Guardar)]
        [InlineData(Key.P, ModifierKeys.Control, MainWindow.AccionAtajo.ExportarPdf)]
        [InlineData(Key.Escape, ModifierKeys.None, MainWindow.AccionAtajo.Escape)]
        [InlineData(Key.N, ModifierKeys.None, MainWindow.AccionAtajo.Ninguna)]
        [InlineData(Key.S, ModifierKeys.Control | ModifierKeys.Shift, MainWindow.AccionAtajo.Ninguna)]
        [InlineData(Key.Escape, ModifierKeys.Shift, MainWindow.AccionAtajo.Ninguna)]
        public void Atajos_de_teclado(Key tecla, ModifierKeys mods, MainWindow.AccionAtajo esperado)
        {
            MainWindow.AtajoPara(tecla, mods).Should().Be(esperado);
        }
    }
}
