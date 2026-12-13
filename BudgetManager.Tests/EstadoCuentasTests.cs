using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BudgetManager.Models.DTOs;
using BudgetManager.Services;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>Herramientas → Estado de cuentas: cuotas, orden, resumen, calendario por mes, CSV y PDF.</summary>
    public class EstadoCuentasTests
    {
        private static readonly DateTime Hoy = new(2026, 12, 8);

        /// <summary>Total 304.278: seña 121.711,20 y 3 cuotas de 60.855,60, una por mes desde <paramref name="primera"/>.</summary>
        private static PresupuestoDetalleDto Ana(decimal pagado, DateTime primera) => new()
        {
            Id = 4, IdCliente = 4, Cliente = "Ana Gomez", Dni = "30111222", MontoTotal = 304278m, TotalPagado = pagado,
            Descripcion = "• 03.02 - Tratamiento multirradicular (dos conductos) (235.084,00)\n• 05.02 - Consulta (69.194,00)",
            Cuotas = new List<CuotaResumenDto>
            {
                new() { Concepto = "Pago Inicial / Seña", FechaLimite = primera, Monto = 121711.20m },
                new() { Concepto = "Cuota 1 (Mes 1)", FechaLimite = primera.AddMonths(1), Monto = 60855.60m },
                new() { Concepto = "Cuota 2 (Mes 2)", FechaLimite = primera.AddMonths(2), Monto = 60855.60m },
                new() { Concepto = "Cuota 3 (Mes 3)", FechaLimite = primera.AddMonths(3), Monto = 60855.60m },
            }
        };

        private static PresupuestoDetalleDto Leo() => new()
        {
            Id = 1, IdCliente = 1, Cliente = "Leonardo", MontoTotal = 400000m, TotalPagado = 250000m,
            Cuotas = new() { new() { FechaLimite = new DateTime(2026, 10, 1), Monto = 400000m } }
        };

        private static PresupuestoDetalleDto SinPlan() => new()
        {
            Id = 5, IdCliente = 5, Cliente = "Juan Perez", MontoTotal = 500m, Descripcion = "Extraccion simple"
        };

        private static PresupuestoDetalleDto Saldado() => new()
        {
            Id = 7, IdCliente = 7, Cliente = "Beatriz", MontoTotal = 1000m, TotalPagado = 1000m,
            Cuotas = new() { new() { FechaLimite = new DateTime(2026, 11, 10), Monto = 1000m } }
        };

        // ---------- Cuotas ----------

        [Fact]
        public void Lo_pagado_se_aplica_a_las_cuotas_en_orden()
        {
            // Pagó la seña y la mitad de la cuota 1, que venció el 05/12.
            var cuotas = EstadoCuentas.CuotasDe(Ana(121711.20m + 30000m, new DateTime(2026, 11, 5)), Hoy);

            cuotas.Select(c => c.Estado).Should().Equal(
                EstadoCuota.Pagada, EstadoCuota.Vencida, EstadoCuota.PorVencer, EstadoCuota.PorVencer);
            cuotas[0].Concepto.Should().Be("Pago Inicial / Seña");
            cuotas[1].Pagado.Should().Be(30000m);
            cuotas[1].Falta.Should().Be(30855.60m);
            cuotas[1].TextoEstado.Should().Be("⚠ Vencida (parcial)");
            cuotas[2].PagadoTexto.Should().Be("—");
        }

        [Fact]
        public void Pago_parcial_de_una_cuota_que_todavia_no_vence()
        {
            var cuotas = EstadoCuentas.CuotasDe(Ana(121711.20m + 10000m, Hoy), Hoy);
            cuotas[1].Estado.Should().Be(EstadoCuota.Parcial);
            cuotas[1].TextoEstado.Should().Be("Pago parcial");
        }

        [Fact]
        public void Sin_concepto_se_numeran_las_cuotas()
        {
            var p = Ana(0m, Hoy);
            foreach (var c in p.Cuotas) c.Concepto = "";
            EstadoCuentas.CuotasDe(p, Hoy).Select(c => c.Concepto).Should().Equal("Pago inicial", "Cuota 1", "Cuota 2", "Cuota 3");
        }

        // ---------- Por paciente ----------

        [Fact]
        public void Orden_atrasados_primero_despues_con_saldo_y_al_final_saldados()
        {
            var cuentas = EstadoCuentas.Cuentas(new[] { Saldado(), Ana(121711.20m, Hoy), SinPlan(), Leo() }, Hoy);

            // Sin plan de cuotas, todo el saldo cuenta como atrasado (igual que en el encabezado).
            cuentas.Select(c => c.Cliente).Should().Equal("Leonardo", "Juan Perez", "Ana Gomez", "Beatriz");
            cuentas[0].Atrasado.Should().Be(150000m);
            cuentas[0].EstadoCobro.Should().Be("Atrasado");
            cuentas[1].TienePlan.Should().BeFalse();
            cuentas[2].Descripcion.Should().Be("Tratamiento multirradicular (dos conductos) + 1 más");
            cuentas[2].PorcentajePagado.Should().Be(40);
            cuentas[3].SaldoTexto.Should().Be("$ 0,00");
        }

        [Fact]
        public void Pago_de_mas_se_muestra_como_saldo_a_favor()
        {
            var p = SinPlan();
            p.TotalPagado = 700m;
            var c = EstadoCuentas.Cuentas(new[] { p }, Hoy).Single();
            c.Saldo.Should().Be(0m);
            c.SaldoTexto.Should().Be("A favor $ 200,00");
        }

        [Fact]
        public void Filtros_de_la_lista()
        {
            var cuentas = EstadoCuentas.Cuentas(new[] { Saldado(), Ana(121711.20m, Hoy), Leo() }, Hoy);

            cuentas.Where(c => EstadoCuentas.CumpleFiltro(c, null, soloConSaldo: true, soloAtrasados: false))
                .Should().HaveCount(2);
            cuentas.Where(c => EstadoCuentas.CumpleFiltro(c, "", false, soloAtrasados: true))
                .Select(c => c.Cliente).Should().Equal("Leonardo");
            cuentas.Where(c => EstadoCuentas.CumpleFiltro(c, "gomez", false, false)).Should().ContainSingle();
            cuentas.Where(c => EstadoCuentas.CumpleFiltro(c, "30111", false, false)).Should().ContainSingle("busca por DNI");
            cuentas.Where(c => EstadoCuentas.CumpleFiltro(c, "multirradicular", false, false)).Should().ContainSingle("busca en el tratamiento");
            cuentas.Where(c => EstadoCuentas.CumpleFiltro(c, "LEONÁRDO", false, false)).Should().ContainSingle("sin importar mayúsculas ni tildes");
        }

        // ---------- Resumen ----------

        [Fact]
        public void Resumen_de_la_ventana()
        {
            // Ana: seña hoy (pagada) y cuotas 08/01, 08/02, 08/03.
            var r = EstadoCuentas.Resumen(new[] { Ana(121711.20m, Hoy), Leo(), SinPlan(), Saldado() }, Hoy);

            r.SaldoTotal.Should().Be(182566.80m + 150000m + 500m);
            r.Atrasado.Should().Be(150000m + 500m, "sin plan, todo el saldo cuenta como atrasado (igual que el encabezado)");
            r.ACobrarEsteMes.Should().Be(0m, "la seña de diciembre ya está pagada");
            r.ACobrarProximos3Meses.Should().Be(3 * 60855.60m);
            r.PresupuestosConSaldo.Should().Be(3);
            r.PresupuestosSinPlan.Should().Be(1);
            r.SaldoSinPlan.Should().Be(500m);
        }

        // ---------- Por mes ----------

        [Fact]
        public void Calendario_con_columnas_antes_y_despues_y_totales_que_cierran()
        {
            // Ventana: sep 2026 a jun 2027. Leo debe desde oct (dentro). Ana con primera cuota en may 2027:
            // seña may, cuotas jun, jul, ago -> jul y ago caen en "Después".
            var cal = EstadoCuentas.Calendario(new[] { Ana(0m, new DateTime(2027, 5, 8)), Leo(), SinPlan() }, Hoy);

            cal.Meses.First().Titulo.Should().Be("Sep 2026");
            cal.Meses.Last().Titulo.Should().Be("Después");
            cal.Meses.Should().ContainSingle(m => m.EsMesActual).Which.Titulo.Should().Be("Dic 2026");
            cal.Meses.Should().NotContain(m => m.EsAnterior, "no hay nada pendiente antes de septiembre");

            cal.Filas.Select(f => f.Cliente).Should().Equal("Ana Gomez · N° 4", "Leonardo · N° 1", "TOTAL");
            var leo = cal.Filas[1];
            int oct = cal.Meses.FindIndex(m => m.Mes == 10);
            leo.Celdas[oct].Estado.Should().Be("Vencida");
            leo.Celdas[oct].Falta.Should().Be(150000m);
            leo.Celdas[oct].Texto.Should().Be("$ 150.000,00");

            var total = cal.Filas.Last();
            total.EsTotal.Should().BeTrue();
            total.Falta.Should().Be(304278m + 150000m, "el total cierra con lo que falta de los presupuestos con plan");
            cal.Meses.Last().Falta.Should().Be(2 * 60855.60m);
        }

        [Fact]
        public void Deudas_viejas_van_a_la_columna_antes()
        {
            var viejo = Leo();
            viejo.Cuotas[0].FechaLimite = new DateTime(2026, 3, 1);
            var cal = EstadoCuentas.Calendario(new[] { viejo, Saldado() }, Hoy);

            cal.Meses.First().EsAnterior.Should().BeTrue();
            cal.Meses.First().Titulo.Should().Be("Antes");
            cal.Filas.Single(f => f.Cliente.StartsWith("Leonardo")).Celdas[0].Estado.Should().Be("Vencida");
            cal.Filas.Single(f => f.Cliente.StartsWith("Beatriz")).Celdas
                .Single(c => c.Monto > 0).Estado.Should().Be("Pagada");
        }

        [Fact]
        public void Celda_con_pago_parcial()
        {
            var cal = EstadoCuentas.Calendario(new[] { Ana(121711.20m + 10000m, Hoy) }, Hoy);
            int ene = cal.Meses.FindIndex(m => m.Mes == 1);
            var celda = cal.Filas[0].Celdas[ene];
            celda.Estado.Should().Be("Parcial");
            celda.Detalle.Should().Contain("Cuota 1 (Mes 1)").And.Contain("08/01/2027");
        }

        // ---------- Exportación ----------

        [Fact]
        public void Csv_tiene_las_secciones_y_numeros_con_coma()
        {
            var listado = new[] { Ana(121711.20m, Hoy), Leo() };
            var csv = EstadoCuentas.ConstruirCsv(
                EstadoCuentas.Resumen(listado, Hoy), EstadoCuentas.Cuentas(listado, Hoy), EstadoCuentas.Calendario(listado, Hoy), Hoy);

            csv.Should().StartWith("Estado de cuentas al 08/12/2026");
            csv.Should().Contain("POR PACIENTE").And.Contain("CUOTAS").And.Contain("POR MES");
            csv.Should().Contain("1;Leonardo;;;400000,00;250000,00;150000,00;150000,00;62;");
            csv.Should().Contain("Cuota 1 (Mes 1);08/01/2027;60855,60;0,00;60855,60;Por vencer");
        }

        [Fact]
        public void Pdf_del_estado_de_cuentas()
        {
            var path = Path.Combine(Path.GetTempPath(), $"estado_cuentas_{Guid.NewGuid():N}.pdf");
            try
            {
                var listado = new[] { Ana(121711.20m, Hoy), Leo(), SinPlan(), Saldado() };
                PresupuestoPdfGenerator.GenerarPdfEstadoCuentas(path,
                    EstadoCuentas.Resumen(listado, Hoy), EstadoCuentas.Cuentas(listado, Hoy), EstadoCuentas.Calendario(listado, Hoy), Hoy);

                File.Exists(path).Should().BeTrue();
                File.ReadAllBytes(path).Take(4).Should().Equal((byte)'%', (byte)'P', (byte)'D', (byte)'F');
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Fact]
        public void Herramientas_tiene_la_opcion()
        {
            var raiz = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            File.ReadAllText(Path.Combine(raiz, "BudgetManager", "MainWindow.xaml"))
                .Should().Contain("Click=\"MenuEstadoCuentas_Click\"");
            var ventana = File.ReadAllText(Path.Combine(raiz, "BudgetManager", "EstadoCuentasWindow.xaml"));
            ventana.Should().Contain("x:Name=\"dgvCuentas\"").And.Contain("x:Name=\"dgvCalendario\"");
        }
    }
}
