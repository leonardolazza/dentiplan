using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BudgetManager.Coordinadores;
using BudgetManager.Helpers;
using BudgetManager.Models.Catalogos;
using BudgetManager.Models.DTOs;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Tests de las mejoras:
    /// - Opción 1: Personalización del consultorio en consultorio.json y PDFs.
    /// - Opción 4: Control de presupuestos vencidos (FechaCreacion + ValidezDias) y recálculo con aranceles vigentes.
    /// - Opción 5: KPIs del dashboard principal (Cobrado mes, Saldo pendiente, Activos/Saldados/Vencidos).
    /// </summary>
    public class ConsultorioVencimientoDashboardTests : IDisposable
    {
        private readonly string _tempConfigPath = Path.Combine(Path.GetTempPath(), $"consultorio_test_{Guid.NewGuid():N}.json");

        public void Dispose()
        {
            if (File.Exists(_tempConfigPath)) File.Delete(_tempConfigPath);
            ConsultorioConfigService.Cargar(_tempConfigPath); // limpia estado en memoria
            CatalogoTratamientos.Overrides.Clear();
        }

        [Fact]
        public void ConsultorioConfigService_guarda_carga_y_genera_pdf_con_datos_del_consultorio()
        {
            PdfSharp.Fonts.GlobalFontSettings.FontResolver = new WindowsFontResolver();

            var cfg = new ConfiguracionConsultorio
            {
                NombreConsultorio = "Clínica Dental Norte",
                ProfesionalTitular = "Dra. Sofía Pérez",
                Matricula = "MN 45678",
                Direccion = "Av. Libertador 1234",
                Telefono = "11-5555-0000",
                Email = "turnos@clinicanorte.com"
            };

            ConsultorioConfigService.Guardar(cfg, _tempConfigPath);
            var recargado = ConsultorioConfigService.Cargar(_tempConfigPath);

            recargado.TieneDatos.Should().BeTrue();
            recargado.NombreConsultorio.Should().Be("Clínica Dental Norte");
            recargado.ResumenContacto().Should().Contain("Dra. Sofía Pérez (Mat. MN 45678)");
            recargado.ResumenContacto().Should().Contain("Av. Libertador 1234");

            string pdfPath = Path.Combine(Path.GetTempPath(), $"presu_consultorio_{Guid.NewGuid():N}.pdf");
            try
            {
                PresupuestoPdfGenerator.GenerarPdf(
                    pdfPath, "Juan Paciente", "11-1234", "01.01 - Consulta", "Dra. Sofía Pérez",
                    "Presupuestado", 15, "Control inicial", 50000m, Array.Empty<CuotaDto>());

                File.Exists(pdfPath).Should().BeTrue();
                new FileInfo(pdfPath).Length.Should().BeGreaterThan(200);
            }
            finally
            {
                if (File.Exists(pdfPath)) File.Delete(pdfPath);
            }
        }

        [Fact]
        public void PresupuestoDto_EvaluarVencimiento_marca_vencido_solo_si_esta_Presupuestado_y_supero_validez()
        {
            var hoy = new DateTime(2026, 11, 20);

            // Creado hace 20 días con validez 15 días en estado Presupuestado -> VENCIDO
            PresupuestoDto.EvaluarVencimiento("Presupuestado", hoy.AddDays(-20), 15, hoy).Should().BeTrue();

            // Creado hace 10 días con validez 15 días -> VIGENTE
            PresupuestoDto.EvaluarVencimiento("Presupuestado", hoy.AddDays(-10), 15, hoy).Should().BeFalse();

            // Ya aceptado o en curso -> NO cuenta como presupuesto vencido
            PresupuestoDto.EvaluarVencimiento("Aceptado", hoy.AddDays(-30), 15, hoy).Should().BeFalse();
            PresupuestoDto.EvaluarVencimiento("En Curso", hoy.AddDays(-30), 15, hoy).Should().BeFalse();
            PresupuestoDto.EvaluarVencimiento("Saldado", hoy.AddDays(-30), 15, hoy).Should().BeFalse();
        }

        [Fact]
        public void RecalcularPresupuestoConArancelesVigentes_actualiza_monto_y_lineas_con_overrides_actuales()
        {
            CatalogoTratamientos.Overrides["01.01"] = 60000m;
            CatalogoTratamientos.Overrides["02.05"] = 110000m;

            string descVieja = "• 01.01 - Consulta vieja (40.000,00)\n• 02.05 - Composite viejo (80.000,00)";
            var (ok, nuevoMonto, nuevaDesc) = UiHelpers.RecalcularPresupuestoConArancelesVigentes("Plan integral", descVieja);

            ok.Should().BeTrue();
            nuevoMonto.Should().Be(170000m);
            nuevaDesc.Should().Contain("60.000,00").And.Contain("110.000,00");
        }

        [Fact]
        public async Task PresupuestoCoordinator_calcula_KPIs_del_dashboard_en_RefrescarTodoAsync()
        {
            var hoy = DateTime.Today;
            var pCtl = new StubPresupuestoController
            {
                Listado = new List<PresupuestoDetalleDto>
                {
                    // Pendiente de 400 y vencido
                    new() { Id = 1, MontoTotal = 1000m, TotalPagado = 600m, Estado = "Presupuestado", FechaCreacion = hoy.AddDays(-30), ValidezDias = 15 },
                    // Saldado exacto
                    new() { Id = 2, MontoTotal = 500m, TotalPagado = 500m, Estado = "Saldado", FechaCreacion = hoy.AddDays(-5), ValidezDias = 15 },
                    // Pago de más (saldo a favor -> saldo pendiente = 0, cuenta como saldado)
                    new() { Id = 3, MontoTotal = 200m, TotalPagado = 250m, Estado = "Saldado", FechaCreacion = hoy, ValidezDias = 15 }
                }
            };
            var pgCtl = new StubPagoControllerConIngresos(150000m);
            var view = new StubPresupuestoView();
            var coord = new PresupuestoCoordinator(pCtl, view, null, pgCtl);

            await coord.RefrescarTodoAsync();

            view.UltimoResumenDashboard.Should().NotBeNull();
            view.UltimoResumenDashboard!.CobradoMesActual.Should().Be(150000m);
            view.UltimoResumenDashboard.SaldoPendienteTotal.Should().Be(400m);
            view.UltimoResumenDashboard.PresupuestosActivos.Should().Be(3);
            view.UltimoResumenDashboard.PresupuestosSaldados.Should().Be(2);
            view.UltimoResumenDashboard.PresupuestosVencidos.Should().Be(1);
        }

        private sealed class StubPagoControllerConIngresos : BudgetManager.Controllers.Interfaces.IPagoController
        {
            private readonly decimal _montoMes;
            public StubPagoControllerConIngresos(decimal montoMes) => _montoMes = montoMes;

            public Task<OperationResult<bool>> RegistrarPagoAsync(CreatePagoDto dto) => Task.FromResult(OperationResult<bool>.Ok(true));
            public Task<OperationResult<bool>> AnularPagoAsync(int idPago) => Task.FromResult(OperationResult<bool>.Ok(true));
            public Task<OperationResult<IEnumerable<ReporteIngresoDto>>> GetReporteIngresosAsync(int mes, int anio) =>
                Task.FromResult(OperationResult<IEnumerable<ReporteIngresoDto>>.Ok(
                    new List<ReporteIngresoDto> { new() { Id = 1, MontoPagado = _montoMes } }));
            public Task<OperationResult<IEnumerable<IngresoMensualDto>>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta) =>
                Task.FromResult(OperationResult<IEnumerable<IngresoMensualDto>>.Ok(new List<IngresoMensualDto>()));
            public Task<OperationResult<IEnumerable<PagoDto>>> GetByClienteIdAsync(int clienteId) =>
                Task.FromResult(OperationResult<IEnumerable<PagoDto>>.Ok(new List<PagoDto>()));
            public Task<OperationResult<IEnumerable<PagoDto>>> GetByPresupuestoIdAsync(int presupuestoId) =>
                Task.FromResult(OperationResult<IEnumerable<PagoDto>>.Ok(new List<PagoDto>()));
        }
    }
}
