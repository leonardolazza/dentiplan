using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Controllers;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;
using BudgetManager.Repositories.Implementations;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Services.Implementations;
using BudgetManager.Services.Interfaces;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Tests de comportamiento del backend del reporte de ingresos:
    /// filtro por mes/año en el repositorio (contra SQLite real), mapeo a
    /// ReporteIngresoDto en el servicio, y envoltura en OperationResult en el controller.
    /// </summary>
    public class ReporteIngresosTests
    {
        #region Repositorio (integración SQLite)

        [Fact]
        public async Task GetByMesAnioAsync_filtra_por_mes_anio_e_ignora_inactivos()
        {
            using var db = new SqliteTestDatabase();
            var context = db.CreateContext();
            var repo = new PagoRepository();

            // Cliente + presupuesto base
            var cliente = new Cliente { Nombre = "Ana López", Dni = "11111111", Activo = true };
            var clienteRepo = new ClienteRepository();
            var clienteId = await clienteRepo.InsertAsync(cliente, context);

            var presu = new Presupuesto
            {
                IdCliente = clienteId,
                Descripcion = "P1",
                MontoTotal = 1000m,
                Tratamiento = "Limpieza",
                Estado = "Pendiente",
                Doctor = "Dr",
                ValidezDias = 15,
                MesAviso = 1,
                Activo = true
            };
            var presuRepo = new PresupuestoRepository();
            var presuId = await presuRepo.InsertAsync(presu, context);

            // Pago del mes/año buscado (agosto 2026)
            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 3000m, FechaPago = new DateTime(2026, 8, 10), Activo = true }, context);
            // Pago de OTRO mes (julio 2026) -> debe quedar afuera
            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 1000m, FechaPago = new DateTime(2026, 7, 20), Activo = true }, context);
            // Pago del mes buscado pero INACTIVO -> debe quedar afuera
            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 9999m, FechaPago = new DateTime(2026, 8, 25), Activo = false }, context);

            var resultado = (await repo.GetByMesAnioAsync(8, 2026, context)).ToList();

            resultado.Should().HaveCount(1);
            resultado[0].MontoPagado.Should().Be(3000m);
            resultado[0].FechaPago.Month.Should().Be(8);
            // El Include trajo Presupuesto -> Cliente
            var pago = resultado[0];
            pago.Presupuesto.Should().NotBeNull();
            pago.Presupuesto!.Cliente.Should().NotBeNull();
            pago.Presupuesto.Cliente!.Nombre.Should().Be("Ana López");

            await context.DisposeAsync();
        }

        #endregion

        #region Servicio (stub de repositorio)

        private sealed class PagoRepoConPresupuesto : IPagoRepository
        {
            private readonly List<Pago> _data;
            public PagoRepoConPresupuesto(List<Pago> data) => _data = data;

            public Task<IEnumerable<Pago>> GetByMesAnioAsync(int mes, int anio, BudgetDbContext? context = null)
                => Task.FromResult(_data.AsEnumerable());

            public Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime d, DateTime h, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<IngresoMensualDto>());
            public Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PagoDto>());
            public Task<IEnumerable<PagoDto>> GetByPresupuestoIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PagoDto>());

            public Task<Pago?> GetByIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult<Pago?>(null);
            public Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null) => Task.FromResult(0);

            // Miembros no usados por el test del reporte
            public Task<IEnumerable<Pago>> GetAllActiveAsync(BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<Pago>());
            public Task<PagedResult<Pago>> GetPagedAsync(int p, int s, BudgetDbContext? context = null) => Task.FromResult(new PagedResult<Pago>(new List<Pago>(), 0, p, s));
            public Task<decimal> GetTotalPagadoByPresupuestoIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0m);
            public Task<int> InsertAsync(Pago p, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByPresupuestoIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
        }

        private sealed class PresupuestoRepoStub : IPresupuestoRepository
        {
            public Task<Presupuesto?> GetByIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult<Presupuesto?>(null);
            public Task<IEnumerable<Presupuesto>> GetAllActiveAsync(BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<Presupuesto>());
            public Task<IEnumerable<PresupuestoDetalleDto>> GetDetallesActiveAsync(BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int p, int s, BudgetDbContext? context = null) => Task.FromResult(new PagedResult<PresupuestoDetalleDto>(new List<PresupuestoDetalleDto>(), 0, p, s));
            public Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync(int mes, BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<int> InsertAsync(Presupuesto p, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> UpdateAsync(Presupuesto p, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
        }

        [Fact]
        public async Task GetReporteIngresosAsync_mapea_pago_a_dto_con_cliente_y_tratamiento()
        {
            var cliente = new Cliente { Nombre = "Juan Pérez", Dni = "22222222", Activo = true };
            var presu = new Presupuesto { IdCliente = 1, Tratamiento = "Ortodoncia", Activo = true, Cliente = cliente };

            var pagos = new List<Pago>
            {
                new Pago { Id = 1, IdPresupuesto = 10, MontoPagado = 5000m, FechaPago = new DateTime(2026, 8, 5), Activo = true, Presupuesto = presu },
                new Pago { Id = 2, IdPresupuesto = 11, MontoPagado = 2500m, FechaPago = new DateTime(2026, 8, 12), Activo = true, Presupuesto = null }
            };

            var service = new PagoService(new PagoRepoConPresupuesto(pagos), new PresupuestoRepoStub(), new UnitOfWorkFactoryStub());

            var reporte = (await service.GetReporteIngresosAsync(8, 2026)).ToList();

            reporte.Should().HaveCount(2);
            reporte[0].NombreCliente.Should().Be("Juan Pérez");
            reporte[0].Tratamiento.Should().Be("Ortodoncia");
            reporte[0].MontoPagado.Should().Be(5000m);
            // Pago sin presupuesto -> fallback
            reporte[1].NombreCliente.Should().Be("(sin cliente)");
            reporte[1].Tratamiento.Should().Be("(sin tratamiento)");
        }

        #endregion

        #region Controller (stub de servicio)

        private sealed class PagoServiceStub : IPagoService
        {
            private readonly IEnumerable<ReporteIngresoDto> _reporte;
            public PagoServiceStub(IEnumerable<ReporteIngresoDto> reporte) => _reporte = reporte;

            public Task<IEnumerable<PagoDto>> GetAllActiveAsync() => Task.FromResult(Enumerable.Empty<PagoDto>());
            public Task<bool> RegistrarPagoAsync(CreatePagoDto dto) => Task.FromResult(true);
            public Task<bool> AnularPagoAsync(int idPago) => Task.FromResult(true);
            public Task<IEnumerable<ReporteIngresoDto>> GetReporteIngresosAsync(int mes, int anio)
                => Task.FromResult(_reporte);
            public Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime d, DateTime h) => Task.FromResult(Enumerable.Empty<IngresoMensualDto>());
            public Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int id) => Task.FromResult(Enumerable.Empty<PagoDto>());
            public Task<IEnumerable<PagoDto>> GetByPresupuestoIdAsync(int id) => Task.FromResult(Enumerable.Empty<PagoDto>());
        }

        [Fact]
        public async Task Controller_GetReporteIngresosAsync_devuelve_Ok_con_lista()
        {
            var datos = new List<ReporteIngresoDto>
            {
                new ReporteIngresoDto { Id = 1, FechaPago = new DateTime(2026, 8, 1), NombreCliente = "Ana", Tratamiento = "X", MontoPagado = 100m }
            };

            var controller = new PagoController(new PagoServiceStub(datos), null!);

            var result = await controller.GetReporteIngresosAsync(8, 2026);

            result.Success.Should().BeTrue();
            result.Data.Should().NotBeNull();
            var lista = result.Data!.ToList();
            lista.Count.Should().Be(1);
            lista[0].NombreCliente.Should().Be("Ana");
        }

        [Fact]
        public async Task Controller_GetReporteIngresosAsync_mes_fuera_de_rango_devuelve_Fail()
        {
            var controller = new PagoController(new PagoServiceStub(new List<ReporteIngresoDto>()), null!);

            var result = await controller.GetReporteIngresosAsync(13, 2026);

            result.Success.Should().BeFalse();
        }

        [Fact]
        public void ReportesIngresosWindow_calcula_desglose_por_modalidad_y_exporta_CSV_y_PDF()
        {
            PdfSharp.Fonts.GlobalFontSettings.FontResolver = new WindowsFontResolver();

            var lista = new List<ReporteIngresoDto>
            {
                new() { Id = 1, FechaPago = new DateTime(2026, 8, 5), NombreCliente = "Ana López", Tratamiento = "Endodoncia", Modalidad = "Efectivo", MontoPagado = 10000m },
                new() { Id = 2, FechaPago = new DateTime(2026, 8, 12), NombreCliente = "Carlos Gómez", Tratamiento = "Corona", Modalidad = "Transferencia", MontoPagado = 25000m },
                new() { Id = 3, FechaPago = new DateTime(2026, 8, 18), NombreCliente = "Laura Ruiz", Tratamiento = "Composite", Modalidad = "Tarjeta", MontoPagado = 15000m }
            };

            var (efectivo, transferencia, tarjeta, total) = ReportesIngresosWindow.CalcularDesglosePorModalidad(lista);
            efectivo.Should().Be(10000m);
            transferencia.Should().Be(25000m);
            tarjeta.Should().Be(15000m);
            total.Should().Be(50000m);

            string csv = ReportesIngresosWindow.ConstruirCsvReporteIngresos(lista, "Agosto 2026");
            csv.Should().Contain("Fecha;Paciente;Tratamiento;Medio de Pago;Monto");
            csv.Should().Contain("Ana López;Endodoncia;Efectivo;");
            csv.Should().Contain("Subtotal Transferencia;");
            csv.Should().Contain("TOTAL GENERAL;");

            string pdfTemp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"reporte_ingresos_test_{Guid.NewGuid():N}.pdf");
            try
            {
                PresupuestoPdfGenerator.GenerarPdfReporteIngresos(pdfTemp, "Agosto", 2026, lista);
                System.IO.File.Exists(pdfTemp).Should().BeTrue();
                new System.IO.FileInfo(pdfTemp).Length.Should().BeGreaterThan(0);
            }
            finally
            {
                if (System.IO.File.Exists(pdfTemp)) System.IO.File.Delete(pdfTemp);
            }
        }

        #endregion
    }
}
