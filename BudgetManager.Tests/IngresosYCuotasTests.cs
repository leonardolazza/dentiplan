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
    /// Tests de los nuevos endpoints de la Fase 1:
    ///  - IngresosMensuales (Pago) para el grafico.
    ///  - Pagos por cliente (Pago) y Presupuestos por cliente (Presupuesto) para la historia del paciente.
    ///  - Cuotas por vencer (Presupuesto) para los recordatorios.
    /// Integracion contra SQLite para los repos; stubs para service/controller.
    /// </summary>
    public class IngresosYCuotasTests
    {
        #region Repositorio (integracion SQLite)

        private static async Task<(SqliteTestDatabase db, int clienteId, int presuId)> SembrarBase()
        {
            var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();

            var clienteRepo = new ClienteRepository();
            var clienteId = await clienteRepo.InsertAsync(
                new Cliente { Nombre = "Paciente Base", Dni = "12345678", Activo = true }, ctx);

            var presuRepo = new PresupuestoRepository();
            var presuId = await presuRepo.InsertAsync(new Presupuesto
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
            }, ctx);

            return (db, clienteId, presuId);
        }

        [Fact]
        public async Task Pago_GetIngresosPorMesAsync_agrupa_y_suma_por_mes_ignora_inactivos()
        {
            var (db, _, presuId) = await SembrarBase();
            var ctx = db.CreateContext();
            var repo = new PagoRepository();

            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 1000m, FechaPago = new DateTime(2026, 1, 10), Activo = true }, ctx);
            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 500m, FechaPago = new DateTime(2026, 1, 20), Activo = true }, ctx);
            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 2000m, FechaPago = new DateTime(2026, 2, 5), Activo = true }, ctx);
            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 9999m, FechaPago = new DateTime(2026, 1, 30), Activo = false }, ctx);

            var serie = (await repo.GetIngresosPorMesAsync(
                new DateTime(2026, 1, 1), new DateTime(2026, 2, 28), ctx)).ToList();

            serie.Should().HaveCount(2);
            serie[0].Anio.Should().Be(2026);
            serie[0].Mes.Should().Be(1);
            serie[0].Total.Should().Be(1500m); // 1000 + 500 (el inactivo se ignora)
            serie[1].Mes.Should().Be(2);
            serie[1].Total.Should().Be(2000m);

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task Pago_GetByClienteIdAsync_filtra_por_cliente_y_orden_desc()
        {
            var (db, clienteId, presuId) = await SembrarBase();
            var ctx = db.CreateContext();
            var repo = new PagoRepository();

            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 100m, FechaPago = new DateTime(2026, 1, 1), Activo = true }, ctx);
            await repo.InsertAsync(new Pago { IdPresupuesto = presuId, MontoPagado = 200m, FechaPago = new DateTime(2026, 3, 1), Activo = true }, ctx);

            var pagos = (await repo.GetByClienteIdAsync(clienteId, ctx)).ToList();
            pagos.Should().HaveCount(2);
            // Mas reciente primero
            pagos[0].FechaPago.Month.Should().Be(3);
            pagos[1].FechaPago.Month.Should().Be(1);

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task Presupuesto_GetByClienteIdAsync_devuelve_presupuestos_del_cliente()
        {
            var (db, clienteId, _) = await SembrarBase();
            var ctx = db.CreateContext();
            var repo = new PresupuestoRepository();

            var lista = (await repo.GetByClienteIdAsync(clienteId, ctx)).ToList();
            lista.Should().HaveCount(1);
            lista[0].IdCliente.Should().Be(clienteId);

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task Presupuesto_GetCuotasPorVencerAsync_filtra_por_rango_e_incluye_cliente()
        {
            var (db, clienteId, presuId) = await SembrarBase();
            var ctx = db.CreateContext();
            var cuotaRepo = new CuotaRepository();

            // Cuota DENTRO del rango
            await cuotaRepo.InsertAsync(new Cuota
            {
                IdPresupuesto = presuId,
                Concepto = "Cuota 1",
                FechaLimite = new DateTime(2026, 8, 15),
                Monto = 500m,
                Modalidad = "Efectivo",
                Activo = true
            }, ctx);
            // Cuota FUERA del rango (mes siguiente)
            await cuotaRepo.InsertAsync(new Cuota
            {
                IdPresupuesto = presuId,
                Concepto = "Cuota 2",
                FechaLimite = new DateTime(2026, 9, 15),
                Monto = 500m,
                Modalidad = "Efectivo",
                Activo = true
            }, ctx);

            var cuotas = (await new PresupuestoRepository().GetCuotasPorVencerAsync(
                new DateTime(2026, 8, 1), new DateTime(2026, 8, 31), ctx)).ToList();

            cuotas.Should().HaveCount(1);
            cuotas[0].Concepto.Should().Be("Cuota 1");
            cuotas[0].IdCliente.Should().Be(clienteId);
            cuotas[0].NombreCliente.Should().Be("Paciente Base");

            await ctx.DisposeAsync();
        }

        #endregion

        #region Servicio (stub de repositorio)

        private sealed class PagoRepoStub : IPagoRepository
        {
            public Task<IEnumerable<Pago>> GetAllActiveAsync(BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<Pago>());
            public Task<Pago?> GetByIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult<Pago?>(null);
            public Task<PagedResult<Pago>> GetPagedAsync(int p, int s, BudgetDbContext? c = null) => Task.FromResult(new PagedResult<Pago>(new List<Pago>(), 0, p, s));
            public Task<decimal> GetTotalPagadoByPresupuestoIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(0m);
            public Task<IEnumerable<Pago>> GetByMesAnioAsync(int m, int a, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<Pago>());
            public Task<int> InsertAsync(Pago p, BudgetDbContext? c = null) => Task.FromResult(0);
            public Task<int> SoftDeleteAsync(int id, BudgetDbContext? c = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByPresupuestoIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(0);

            private readonly List<IngresoMensualDto> _serie;
            private readonly List<PagoDto> _pagos;
            public PagoRepoStub(List<IngresoMensualDto> serie, List<PagoDto> pagos) { _serie = serie; _pagos = pagos; }
            public Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime d, DateTime h, BudgetDbContext? c = null) => Task.FromResult(_serie.AsEnumerable());
            public Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(_pagos.AsEnumerable());
        }

        private sealed class PresupuestoRepoStub : IPresupuestoRepository
        {
            public Task<Presupuesto?> GetByIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult<Presupuesto?>(null);
            public Task<IEnumerable<Presupuesto>> GetAllActiveAsync(BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<Presupuesto>());
            public Task<IEnumerable<PresupuestoDetalleDto>> GetDetallesActiveAsync(BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int p, int s, BudgetDbContext? c = null) => Task.FromResult(new PagedResult<PresupuestoDetalleDto>(new List<PresupuestoDetalleDto>(), 0, p, s));
            public Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync(int m, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<int> InsertAsync(Presupuesto p, BudgetDbContext? c = null) => Task.FromResult(0);
            public Task<int> UpdateAsync(Presupuesto p, BudgetDbContext? c = null) => Task.FromResult(0);
            public Task<int> SoftDeleteAsync(int id, BudgetDbContext? c = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(0);

            private readonly List<PresupuestoDetalleDto> _presus;
            private readonly List<CuotaPorVencerDto> _cuotas;
            public PresupuestoRepoStub(List<PresupuestoDetalleDto> presus, List<CuotaPorVencerDto> cuotas) { _presus = presus; _cuotas = cuotas; }
            public Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(_presus.AsEnumerable());
            public Task<IEnumerable<CuotaPorVencerDto>> GetCuotasPorVencerAsync(DateTime d, DateTime h, BudgetDbContext? c = null) => Task.FromResult(_cuotas.AsEnumerable());
        }

        [Fact]
        public async Task PagoService_GetIngresosPorMesAsync_valida_rango()
        {
            var service = new PagoService(
                new PagoRepoStub(new List<IngresoMensualDto>(), new List<PagoDto>()),
                new PresupuestoRepoStub(new List<PresupuestoDetalleDto>(), new List<CuotaPorVencerDto>()));

            // desde > hasta -> debe lanzar ValidationException
            Func<Task> act = async () => await service.GetIngresosPorMesAsync(new DateTime(2026, 5, 1), new DateTime(2026, 1, 1));
            await act.Should().ThrowAsync<Exceptions.ValidationException>();

            // caso valido
            var ok = await service.GetIngresosPorMesAsync(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            ok.Should().BeEmpty();
        }

        #endregion

        #region Controller (stub de servicio)

        private sealed class PagoServiceStub : IPagoService
        {
            public Task<IEnumerable<PagoDto>> GetAllActiveAsync() => Task.FromResult(Enumerable.Empty<PagoDto>());
            public Task<bool> RegistrarPagoAsync(CreatePagoDto dto) => Task.FromResult(true);
            public Task<IEnumerable<ReporteIngresoDto>> GetReporteIngresosAsync(int m, int a) => Task.FromResult(Enumerable.Empty<ReporteIngresoDto>());

            private readonly List<IngresoMensualDto> _serie;
            private readonly List<PagoDto> _pagos;
            public PagoServiceStub(List<IngresoMensualDto> serie, List<PagoDto> pagos) { _serie = serie; _pagos = pagos; }
            public Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime d, DateTime h) => Task.FromResult(_serie.AsEnumerable());
            public Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int id) => Task.FromResult(_pagos.AsEnumerable());
        }

        private sealed class PresupuestoServiceStub : IPresupuestoService
        {
            public Task<PresupuestoDto?> GetByIdAsync(int id) => Task.FromResult<PresupuestoDto?>(null);
            public Task<IEnumerable<PresupuestoDetalleDto>> GetListadoGeneralAsync() => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int p, int s) => Task.FromResult(new PagedResult<PresupuestoDetalleDto>(new List<PresupuestoDetalleDto>(), 0, p, s));
            public Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync() => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<int> GuardarPresupuestoAsync(CreatePresupuestoDto dto) => Task.FromResult(0);
            public Task<int> GuardarUnificadoAsync(CreatePresupuestoUnificadoDto dto) => Task.FromResult(0);
            public Task<bool> ActualizarPresupuestoAsync(UpdatePresupuestoDto dto) => Task.FromResult(true);
            public Task<decimal> ObtenerSaldoRestanteAsync(int id) => Task.FromResult(0m);
            public Task<bool> EliminarPresupuestoAsync(int id) => Task.FromResult(true);
            public Task<IEnumerable<CuotaDto>> ObtenerCuotasPorPresupuestoIdAsync(int id) => Task.FromResult(Enumerable.Empty<CuotaDto>());

            private readonly List<PresupuestoDetalleDto> _presus;
            private readonly List<CuotaPorVencerDto> _cuotas;
            public PresupuestoServiceStub(List<PresupuestoDetalleDto> presus, List<CuotaPorVencerDto> cuotas) { _presus = presus; _cuotas = cuotas; }
            public Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int id) => Task.FromResult(_presus.AsEnumerable());
            public Task<IEnumerable<CuotaPorVencerDto>> GetCuotasPorVencerAsync(DateTime d, DateTime h) => Task.FromResult(_cuotas.AsEnumerable());
        }

        [Fact]
        public async Task PagoController_GetIngresosPorMesAsync_devuelve_Ok()
        {
            var datos = new List<IngresoMensualDto> { new IngresoMensualDto { Anio = 2026, Mes = 1, Total = 1500m } };
            var controller = new PagoController(new PagoServiceStub(datos, new List<PagoDto>()), null!);

            var result = await controller.GetIngresosPorMesAsync(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));

            result.Success.Should().BeTrue();
            result.Data!.ToList()[0].Total.Should().Be(1500m);
        }

        [Fact]
        public async Task PresupuestoController_GetCuotasPorVencerAsync_devuelve_Ok()
        {
            var datos = new List<CuotaPorVencerDto> { new CuotaPorVencerDto { Id = 1, Concepto = "Cuota 1", Monto = 500m } };
            var controller = new PresupuestoController(
                new PresupuestoServiceStub(new List<PresupuestoDetalleDto>(), datos),
                null!, null!, null!);

            var result = await controller.GetCuotasPorVencerAsync(new DateTime(2026, 8, 1), new DateTime(2026, 8, 31));

            result.Success.Should().BeTrue();
            result.Data!.ToList()[0].Concepto.Should().Be("Cuota 1");
        }

        [Fact]
        public async Task PresupuestoController_GetCuotasPorVencerAsync_rango_invalido_devuelve_Fail()
        {
            var controller = new PresupuestoController(
                new PresupuestoServiceStub(new List<PresupuestoDetalleDto>(), new List<CuotaPorVencerDto>()),
                null!, null!, null!);

            var result = await controller.GetCuotasPorVencerAsync(new DateTime(2026, 8, 31), new DateTime(2026, 8, 1));

            result.Success.Should().BeFalse();
        }

        #endregion
    }
}
