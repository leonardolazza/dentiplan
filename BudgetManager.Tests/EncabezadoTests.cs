using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Coordinadores;
using BudgetManager.Helpers;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;
using BudgetManager.Repositories.Implementations;
using BudgetManager.Services;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Encabezado de la pantalla principal: pagos atrasados según el plan de cuotas, lo que vence
    /// esta semana, comparación con el mes anterior, filtros de las tarjetas, franja de deudores,
    /// indicadores (backup, alertas clínicas) y saludo con la fecha.
    /// </summary>
    public class EncabezadoTests
    {
        private static readonly DateTime Hoy = new(2026, 12, 8);

        /// <summary>Plan de Ana: seña 40.000 (8/12), cuotas de 20.000 el 8/1, 8/2 y 8/3.</summary>
        private static PresupuestoDetalleDto ConPlan(decimal pagado, DateTime? primera = null, int idCliente = 1, int id = 1)
        {
            var f = (primera ?? Hoy).Date;
            return new PresupuestoDetalleDto
            {
                Id = id, IdCliente = idCliente, MontoTotal = 100000m, TotalPagado = pagado,
                Cuotas = new List<CuotaResumenDto>
                {
                    new() { FechaLimite = f, Monto = 40000m },
                    new() { FechaLimite = f.AddMonths(1), Monto = 20000m },
                    new() { FechaLimite = f.AddMonths(2), Monto = 20000m },
                    new() { FechaLimite = f.AddMonths(3), Monto = 20000m },
                }
            };
        }

        // ---------- Cuotas impagas y atrasos ----------

        [Fact]
        public void Lo_pagado_se_aplica_a_las_cuotas_en_orden_de_vencimiento()
        {
            var impagas = PanelDelDia.CuotasImpagas(ConPlan(50000m)).ToList();

            impagas.Should().HaveCount(3);
            impagas[0].faltante.Should().Be(10000m, "de la primera cuota de 20.000 ya se cubrieron 10.000");
            impagas.Skip(1).Should().OnlyContain(c => c.faltante == 20000m);
        }

        [Fact]
        public void Un_presupuesto_nuevo_con_cuotas_a_futuro_no_esta_atrasado()
        {
            var p = ConPlan(40000m); // pagó la seña de hoy; el resto vence en los próximos meses
            PanelDelDia.MontoVencido(p, Hoy).Should().Be(0m);
            PanelDelDia.EsDeudorAtrasado(p, Hoy).Should().BeFalse();
        }

        [Fact]
        public void Cuotas_vencidas_sin_pagar_cuentan_como_atraso()
        {
            var p = ConPlan(40000m, primera: Hoy.AddMonths(-2).AddDays(-1)); // vencieron la seña (7/10) y 2 cuotas (7/11, 7/12); pagó solo la seña
            PanelDelDia.MontoVencido(p, Hoy).Should().Be(40000m);
            PanelDelDia.EsDeudorAtrasado(p, Hoy).Should().BeTrue();
        }

        [Fact]
        public void La_cuota_que_vence_hoy_no_esta_atrasada_pero_aparece_en_la_semana()
        {
            var p = ConPlan(0m); // la seña vence hoy y no se pagó
            PanelDelDia.MontoVencido(p, Hoy).Should().Be(0m);
            PanelDelDia.CuotasDeLaSemana(p, Hoy).Should().ContainSingle().Which.faltante.Should().Be(40000m);
        }

        [Fact]
        public void Sin_plan_de_pagos_se_usa_todo_el_saldo_como_antes()
        {
            var sinPlan = new PresupuestoDetalleDto { MontoTotal = 1000m, TotalPagado = 600m };
            PanelDelDia.MontoAtrasado(sinPlan, Hoy).Should().Be(400m);
            PanelDelDia.EsDeudorAtrasado(sinPlan, Hoy).Should().BeTrue();

            var pagoDeMas = new PresupuestoDetalleDto { MontoTotal = 1000m, TotalPagado = 1500m };
            PanelDelDia.EsDeudorAtrasado(pagoDeMas, Hoy).Should().BeFalse();
        }

        [Fact]
        public void Un_plan_con_montos_en_cero_cuenta_como_sin_plan()
        {
            var p = new PresupuestoDetalleDto
            {
                MontoTotal = 500m, TotalPagado = 0m,
                Cuotas = new List<CuotaResumenDto> { new() { FechaLimite = Hoy.AddDays(-10), Monto = 0m } }
            };
            PanelDelDia.TienePlanConFechas(p).Should().BeFalse();
            PanelDelDia.MontoAtrasado(p, Hoy).Should().Be(500m);
        }

        // ---------- Filtros de las tarjetas ----------

        [Theory]
        [InlineData(FiltroRapido.ConSaldo, new[] { 1, 2, 3 })]
        [InlineData(FiltroRapido.Atrasados, new[] { 2 })]
        [InlineData(FiltroRapido.VencenEstaSemana, new[] { 1 })]
        [InlineData(FiltroRapido.Ninguno, new[] { 1, 2, 3, 4 })]
        public void Cada_filtro_deja_solo_los_presupuestos_que_corresponden(FiltroRapido filtro, int[] esperados)
        {
            var lista = new[]
            {
                ConPlan(40000m, Hoy.AddDays(-30), id: 1),                       // al día; una cuota vence esta semana (ver abajo)
                ConPlan(40000m, Hoy.AddMonths(-2).AddDays(-1), id: 2),                      // atrasado
                ConPlan(40000m, Hoy, id: 3),                                    // al día, nada esta semana
                new PresupuestoDetalleDto { Id = 4, MontoTotal = 100m, TotalPagado = 100m }, // saldado
            };
            // El 1 tiene la seña hace 30 días (paga) y la cuota siguiente en 1 mes desde entonces: dentro de la semana.
            lista[0].Cuotas[1].FechaLimite = Hoy.AddDays(3);

            lista.Where(p => PanelDelDia.CumpleFiltro(p, filtro, Hoy)).Select(p => p.Id)
                .Should().BeEquivalentTo(esperados);
        }

        [Fact]
        public async Task Tocar_una_tarjeta_filtra_y_tocarla_de_nuevo_quita_el_filtro()
        {
            var ctl = new StubPresupuestoController
            {
                Listado = new List<PresupuestoDetalleDto>
                {
                    new() { Id = 1, MontoTotal = 1000m, TotalPagado = 400m },
                    new() { Id = 2, MontoTotal = 1000m, TotalPagado = 1000m },
                }
            };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(ctl, view);
            await coord.RefrescarTodoAsync();
            view.UltimoListado!.Items.Should().HaveCount(2);

            coord.AlternarFiltroRapido(FiltroRapido.ConSaldo);
            view.UltimoListado!.Items.Select(p => p.Id).Should().Equal(1);
            view.UltimoFiltroRapido.Should().Be(FiltroRapido.ConSaldo);

            coord.AlternarFiltroRapido(FiltroRapido.ConSaldo);
            view.UltimoListado!.Items.Should().HaveCount(2);
            view.UltimoFiltroRapido.Should().Be(FiltroRapido.Ninguno);
        }

        [Fact]
        public void Nombre_del_filtro_para_el_aviso()
        {
            PanelDelDia.NombreFiltro(FiltroRapido.Atrasados).Should().Be("Con pagos atrasados");
            PanelDelDia.NombreFiltro(FiltroRapido.Ninguno).Should().BeEmpty();
        }

        // ---------- Franja de deudores ----------

        [Fact]
        public async Task La_franja_de_deudores_arranca_plegada_y_excluye_cuotas_a_futuro()
        {
            var hoy = DateTime.Today;
            var ctl = new StubPresupuestoController
            {
                Listado = new List<PresupuestoDetalleDto>
                {
                    ConPlan(40000m, hoy, id: 1),               // recién creado, cuotas a futuro -> no es deudor
                    ConPlan(40000m, hoy.AddMonths(-2).AddDays(-1), id: 2), // atrasado -> deudor
                }
            };
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(ctl, view);

            await coord.CargarAlertasAsync();

            view.UltimosGruposMostrados!.SelectMany(g => g.Deudores).Select(d => d.Id).Should().Equal(2);
            view.AlertasDescartadasUltima.Should().BeTrue("el detalle de deudores arranca plegado");
        }

        // ---------- Resumen y comparación ----------

        [Fact]
        public void Resumen_cuenta_atrasados_cuotas_vencidas_y_semana()
        {
            var lista = new[]
            {
                ConPlan(40000m, Hoy.AddMonths(-2).AddDays(-1), idCliente: 7, id: 1), // 2 cuotas vencidas (40.000)
                ConPlan(0m, Hoy, idCliente: 8, id: 2),                    // seña de 40.000 vence hoy
            };

            var r = PresupuestoCoordinator.CalcularResumenDashboard(lista, 0m, Hoy);

            r.PacientesAtrasados.Should().Be(1);
            r.MontoAtrasado.Should().Be(40000m);
            r.CuotasVencidas.Should().Be(2);
            r.CuotasSemana.Should().Be(1);
            r.MontoSemana.Should().Be(40000m);
            r.PresupuestosConSaldo.Should().Be(2);
        }

        [Theory]
        [InlineData(112, 100, 12)]
        [InlineData(92, 100, -8)]
        [InlineData(100, 100, 0)]
        public void Variacion_porcentual_contra_el_mes_anterior(int actual, int anterior, int esperado)
            => PanelDelDia.VariacionPorcentual(actual, anterior).Should().Be(esperado);

        [Fact]
        public void Sin_cobros_el_mes_anterior_no_hay_porcentaje()
        {
            PanelDelDia.VariacionPorcentual(500m, 0m).Should().BeNull();
            PanelDelDia.TextoVariacion(null, "noviembre").Should().BeEmpty();
        }

        [Fact]
        public void Texto_de_la_variacion()
        {
            PanelDelDia.TextoVariacion(12m, "noviembre").Should().Be("▲ 12% vs. noviembre");
            PanelDelDia.TextoVariacion(-8m, "noviembre").Should().Be("▼ 8% vs. noviembre");
            PanelDelDia.TextoVariacion(0m, "noviembre").Should().Be("= que noviembre");
        }

        [Fact]
        public void Ultimos_meses_completa_con_cero_los_meses_sin_cobros()
        {
            var datos = new[]
            {
                new IngresoMensualDto { Anio = 2026, Mes = 12, Total = 121711.20m },
                new IngresoMensualDto { Anio = 2026, Mes = 8, Total = 250000m },
            };

            var meses = PresupuestoCoordinator.ArmarUltimosMeses(datos, new DateTime(2026, 12, 1), 6);

            meses.Select(m => m.Mes).Should().Equal(7, 8, 9, 10, 11, 12);
            meses.Select(m => m.Total).Should().Equal(0m, 250000m, 0m, 0m, 0m, 121711.20m);
        }

        // ---------- Indicadores y saludo ----------

        [Fact]
        public void Semaforo_del_backup()
        {
            var ahora = new DateTime(2026, 12, 8, 15, 0, 0);
            UiHelpers.EstadoBackup(ahora.AddHours(-2), ahora, false).Should().Be(EstadoIndicador.Ok);
            UiHelpers.EstadoBackup(ahora.AddDays(-3), ahora, false).Should().Be(EstadoIndicador.Atencion);
            UiHelpers.EstadoBackup(null, ahora, false).Should().Be(EstadoIndicador.Problema);
            UiHelpers.EstadoBackup(ahora.AddHours(-1), ahora, true).Should().Be(EstadoIndicador.Problema);
        }

        [Fact]
        public void Saludo_con_la_fecha_en_castellano()
            => UiHelpers.TextoFechaLarga(new DateTime(2026, 12, 8)).Should().Be("Martes 8 de diciembre de 2026");

        // ---------- Base real (SQLite) ----------

        [Fact]
        public async Task El_listado_general_trae_el_plan_de_cuotas_de_cada_presupuesto()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var clienteId = await new ClienteRepository().InsertAsync(
                new Cliente { Nombre = "Ana", Dni = "30111222", Activo = true }, ctx);
            var presuRepo = new PresupuestoRepository();
            var presuId = await presuRepo.InsertAsync(new Presupuesto
            {
                IdCliente = clienteId, Descripcion = "Corona", MontoTotal = 1000m, Tratamiento = "T",
                Estado = "Presupuestado", Doctor = "Dr", ValidezDias = 15, MesAviso = 1, Activo = true
            }, ctx);
            var cuotas = new CuotaRepository();
            await cuotas.InsertAsync(new Cuota { IdPresupuesto = presuId, Concepto = "Seña", FechaLimite = Hoy, Monto = 400m, Modalidad = "Efectivo", Activo = true }, ctx);
            await cuotas.InsertAsync(new Cuota { IdPresupuesto = presuId, Concepto = "C1", FechaLimite = Hoy.AddMonths(1), Monto = 600m, Modalidad = "Efectivo", Activo = true }, ctx);
            await cuotas.InsertAsync(new Cuota { IdPresupuesto = presuId, Concepto = "Baja", FechaLimite = Hoy, Monto = 999m, Modalidad = "Efectivo", Activo = false }, ctx);

            var detalle = (await presuRepo.GetDetallesActiveAsync(ctx)).Single();

            detalle.Cuotas.Select(c => c.Monto).Should().BeEquivalentTo(new[] { 400m, 600m },
                "solo las cuotas activas del presupuesto");
            await ctx.DisposeAsync();
        }

        // ---------- Pantalla ----------

        [Fact]
        public void La_pantalla_tiene_las_tarjetas_la_franja_y_el_menu_herramientas()
        {
            var raiz = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            var xaml = File.ReadAllText(Path.Combine(raiz, "BudgetManager", "MainWindow.xaml"));

            foreach (var nombre in new[] { "cardSaldo", "cardParaCobrar", "cardPresupuestos", "cardCobrado",
                                           "lnkDeudoresPorMes", "bdrFiltroRapido", "bdrBackupEstado",
                                           "bdrProximosVencimientos", "bdrModoNuevo",
                                           "btnHerramientas", "lblFechaHoy", "pnlSparkline" })
                xaml.Should().Contain($"x:Name=\"{nombre}\"");

            xaml.Should().NotContain("bdrAlertasClinicas", "la pastilla de alertas de anotaciones se quitó");
            xaml.Should().NotContain("bdrEditAlertas");
            xaml.Should().NotContain("bdrFranjaDeudores", "la franja naranja repetía la tarjeta roja; ahora es 'Ver por mes' en la tarjeta");
            xaml.Should().NotContain("Header=\"Mes Aviso\"", "la columna se reemplazó por 'Próxima cuota'");

            xaml.Should().NotContain("x:Name=\"btnAlertasHeader\"", "el botón rojo Ver Deudores se reemplazó por la franja");
        }
    }
}
