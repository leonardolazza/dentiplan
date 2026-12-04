using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Exceptions;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;
using BudgetManager.Repositories.Implementations;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Services.Implementations;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// CalculadoraSaldos es pura: se prueba sin BD, pasando los montos directamente.
    /// Esto es lo que justifica extraerla del PresupuestoService god object.
    /// </summary>
    public class CalculadoraSaldosTests
    {
        [Theory]
        [InlineData(1000.0, 0.0, 1000.0)]       // nada pagado
        [InlineData(1000.0, 400.0, 600.0)]      // pago parcial
        [InlineData(1000.0, 1000.0, 0.0)]       // pagado exacto
        [InlineData(1000.0, 1200.0, 0.0)]       // pagado de más -> pendiente 0 (ID-012: saldo a favor, no negativo)
        [InlineData(0.0, 0.0, 0.0)]             // monto cero
        public void CalcularSaldoPendiente_resta_total_pagado(double total, double pagado, double esperado)
        {
            CalculadoraSaldos.CalcularSaldoPendiente((decimal)total, (decimal)pagado).Should().Be((decimal)esperado);
        }

        [Fact]
        public void CalcularSaldo_pago_de_mas_modela_saldo_a_favor()
        {
            // ID-012: 150 pagado vs 100 total -> 50 a favor, pendiente 0 (nunca '-X' implicito).
            var s = CalculadoraSaldos.CalcularSaldo(100m, 150m);
            s.SaldoPendiente.Should().Be(0m);
            s.SaldoAFavor.Should().Be(50m);
        }

        [Fact]
        public void CalcularSaldo_pendiente_positivo_cuando_pago_parcial()
        {
            var s = CalculadoraSaldos.CalcularSaldo(1000m, 400m);
            s.SaldoPendiente.Should().Be(600m);
            s.SaldoAFavor.Should().Be(0m);
        }
    }

    /// <summary>
    /// PresupuestoQueryService delega a los repositorios. Como las lecturas del servicio NO
    /// reciben un contexto (usan context=null -> SQL Server Express en produccion), los tests
    /// usan stubs en memoria de los repos en lugar de SQLite, para ser deterministas y no
    /// depender de la BD de produccion. Esto valida el mapeo DTO y la delegacion.
    /// </summary>
    public class PresupuestoQueryServiceTests
    {
        private sealed class PresupuestoRepoStub : IPresupuestoRepository
        {
            private readonly List<Presupuesto> _presupuestos;
            public PresupuestoRepoStub(List<Presupuesto> presupuestos) => _presupuestos = presupuestos;

            public Task<Presupuesto?> GetByIdAsync(int id, BudgetDbContext? context = null)
                => Task.FromResult(_presupuestos.FirstOrDefault(p => p.Id == id));

            public Task<IEnumerable<Presupuesto>> GetAllActiveAsync(BudgetDbContext? context = null)
                => Task.FromResult(_presupuestos.AsEnumerable());

            public Task<IEnumerable<PresupuestoDetalleDto>> GetDetallesActiveAsync(BudgetDbContext? context = null)
                => Task.FromResult(_presupuestos.Select(p => new PresupuestoDetalleDto
                {
                    Id = p.Id,
                    Descripcion = p.Descripcion,
                    MontoTotal = p.MontoTotal
                }));

            public Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null)
            {
                var items = _presupuestos.Select(p => new PresupuestoDetalleDto
                {
                    Id = p.Id,
                    Descripcion = p.Descripcion,
                    MontoTotal = p.MontoTotal
                }).Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
                return Task.FromResult(new PagedResult<PresupuestoDetalleDto>(items, _presupuestos.Count, pageNumber, pageSize));
            }

            public Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync(int mes, BudgetDbContext? context = null)
                => Task.FromResult(_presupuestos.Where(p => p.MesAviso == mes).Select(p => new PresupuestoDetalleDto
                {
                    Id = p.Id,
                    Descripcion = p.Descripcion,
                    MesAviso = p.MesAviso
                }));

            public Task<int> InsertAsync(Presupuesto presupuesto, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> UpdateAsync(Presupuesto presupuesto, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
        }

        private sealed class CuotaRepoStub : ICuotaRepository
        {
            private readonly List<Cuota> _cuotas;
            public CuotaRepoStub(List<Cuota> cuotas) => _cuotas = cuotas;

            public Task<IEnumerable<Cuota>> GetByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
                => Task.FromResult(_cuotas.Where(c => c.IdPresupuesto == presupuestoId));

            public Task<int> InsertAsync(Cuota cuota, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null) => Task.FromResult(0);
        }

        [Fact]
        public async Task GetByIdAsync_mapea_a_PresupuestoDto()
        {
            var repo = new PresupuestoRepoStub(new List<Presupuesto>
            {
                new Presupuesto { Id = 7, Descripcion = "Bridge", MontoTotal = 50000m, MesAviso = 3,
                                  Tratamiento = "x", Estado = "Pendiente", Doctor = "Dr", ValidezDias = 15, Activo = true }
            });
            var query = new PresupuestoQueryService(repo, new CuotaRepoStub(new List<Cuota>()));

            var dto = await query.GetByIdAsync(7);

            dto.Should().NotBeNull();
            dto!.Id.Should().Be(7);
            dto.Descripcion.Should().Be("Bridge");
            dto.MontoTotal.Should().Be(50000m);
            dto.ValidezDias.Should().Be(15);
        }

        [Fact]
        public async Task ObtenerCuotasPorPresupuestoIdAsync_mapea_cuotas()
        {
            var cuotas = new List<Cuota>
            {
                new Cuota { Id = 1, IdPresupuesto = 5, Concepto = "Seña", Monto = 100m, Modalidad = "Efectivo", Activo = true },
                new Cuota { Id = 2, IdPresupuesto = 5, Concepto = "Cuota 1", Monto = 200m, Modalidad = "Transferencia", Activo = true }
            };
            var query = new PresupuestoQueryService(
                new PresupuestoRepoStub(new List<Presupuesto>()),
                new CuotaRepoStub(cuotas));

            var result = (await query.ObtenerCuotasPorPresupuestoIdAsync(5)).ToList();

            result.Should().HaveCount(2);
            result.Should().Contain(c => c.Concepto == "Seña" && c.Monto == 100m);
        }

        [Fact]
        public async Task GetDetallesPagedAsync_pagina_correctamente()
        {
            var presus = Enumerable.Range(1, 5).Select(i => new Presupuesto
            {
                Id = i,
                Descripcion = $"P{i}",
                MontoTotal = i * 100m
            }).ToList();
            var query = new PresupuestoQueryService(
                new PresupuestoRepoStub(presus),
                new CuotaRepoStub(new List<Cuota>()));

            var page = await query.GetDetallesPagedAsync(2, 2);

            page.Items.Should().HaveCount(2);
            page.TotalCount.Should().Be(5);
            page.Items.First().Id.Should().Be(3);
        }

        [Fact]
        public async Task GetByIdAsync_lanza_si_id_no_positivo()
        {
            var query = new PresupuestoQueryService(
                new PresupuestoRepoStub(new List<Presupuesto>()),
                new CuotaRepoStub(new List<Cuota>()));

            var act = async () => await query.GetByIdAsync(0);
            await act.Should().ThrowAsync<ValidationException>();
        }
    }

    /// <summary>
    /// PresupuestoService.ObtenerSaldoRestanteAsync combina lectura de presupuesto + pagos y
    /// delega el calculo a CalculadoraSaldos. Se prueba con stubs en memoria (sin BD).
    /// </summary>
    public class PresupuestoServiceSaldoTests
    {
        private sealed class PresupuestoRepoStub : IPresupuestoRepository
        {
            private readonly Presupuesto? _presupuesto;
            public PresupuestoRepoStub(Presupuesto? p) => _presupuesto = p;
            public Task<Presupuesto?> GetByIdAsync(int id, BudgetDbContext? context = null)
                => Task.FromResult(_presupuesto);
            public Task<IEnumerable<Presupuesto>> GetAllActiveAsync(BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<Presupuesto>());
            public Task<IEnumerable<PresupuestoDetalleDto>> GetDetallesActiveAsync(BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null) => Task.FromResult(new PagedResult<PresupuestoDetalleDto>(new List<PresupuestoDetalleDto>(), 0, pageNumber, pageSize));
            public Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync(int mes, BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
            public Task<int> InsertAsync(Presupuesto p, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> UpdateAsync(Presupuesto p, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByClienteIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PresupuestoDetalleDto>());
        }

        private sealed class PagoRepoStub : IPagoRepository
        {
            private readonly decimal _totalPagado;
            public PagoRepoStub(decimal totalPagado) => _totalPagado = totalPagado;
            public Task<Pago?> GetByIdAsync(int id, BudgetDbContext? context = null) => Task.FromResult<Pago?>(null);
            public Task<IEnumerable<Pago>> GetAllActiveAsync(BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<Pago>());
            public Task<PagedResult<Pago>> GetPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null) => Task.FromResult(new PagedResult<Pago>(new List<Pago>(), 0, pageNumber, pageSize));
            public Task<decimal> GetTotalPagadoByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null) => Task.FromResult(_totalPagado);
            public Task<IEnumerable<Pago>> GetByMesAnioAsync(int mes, int anio, BudgetDbContext? context = null) => Task.FromResult(Enumerable.Empty<Pago>());
            public Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime d, DateTime h, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<IngresoMensualDto>());
            public Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PagoDto>());
            public Task<IEnumerable<PagoDto>> GetByPresupuestoIdAsync(int id, BudgetDbContext? c = null) => Task.FromResult(Enumerable.Empty<PagoDto>());
            public Task<int> InsertAsync(Pago p, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null) => Task.FromResult(0);
            public Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null) => Task.FromResult(0);
        }

        private static PresupuestoService CrearServicio(Presupuesto? presupuesto, decimal totalPagado)
        {
            // PresupuestoService necesita la UoW factory para los comandos, aunque aqui solo
            // ejercitamos ObtenerSaldoRestanteAsync (lectura). Se le pasa un factory que crea
            // contextos efimeros; no se usan en esta prueba.
            var uowFactory = new UnitOfWorkFactory();
            return new PresupuestoService(
                new ClienteRepository(),
                new PresupuestoRepoStub(presupuesto),
                new PagoRepoStub(totalPagado),
                new CuotaRepository(),
                uowFactory);
        }

        [Fact]
        public async Task ObtenerSaldoRestanteAsync_calcula_monto_menos_pagado()
        {
            var presu = new Presupuesto { Id = 1, MontoTotal = 1000m, Activo = true };
            var servicio = CrearServicio(presu, 400m);

            var saldo = await servicio.ObtenerSaldoRestanteAsync(1);

            saldo.Should().NotBeNull();
            saldo!.SaldoPendiente.Should().Be(600m);
            saldo.SaldoAFavor.Should().Be(0m);
        }

        [Fact]
        public async Task ObtenerSaldoRestanteAsync_lanza_si_presupuesto_inexistente()
        {
            var servicio = CrearServicio(null, 0m);
            var act = async () => await servicio.ObtenerSaldoRestanteAsync(99);
            await act.Should().ThrowAsync<NotFoundException>();
        }
    }
}
