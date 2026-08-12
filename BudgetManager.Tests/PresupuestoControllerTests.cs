using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Controllers;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Validators;
using BudgetManager.Services.Interfaces;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Tests unitarios del PresupuestoController con un stub de IPresupuestoService (sin BD).
    /// Verifica validación de entrada, delegación al servicio y manejo de errores de la capa controller.
    /// </summary>
    public class PresupuestoControllerTests
    {
        private sealed class StubPresupuestoService : IPresupuestoService
        {
            public PagedResult<PresupuestoDetalleDto> Paged =
                new(new List<PresupuestoDetalleDto> { new() { Id = 1 } }, 1, 1, 10);
            public List<PresupuestoDetalleDto> Alertas = new() { new PresupuestoDetalleDto { Id = 1 } };
            public List<PresupuestoDetalleDto> PorCliente = new() { new PresupuestoDetalleDto { Id = 5 } };
            public List<CuotaDto> Cuotas = new() { new CuotaDto { Id = 2, IdPresupuesto = 1 } };
            public decimal Saldo = 600m;
            public bool Actualizado = true;

            public Task<PresupuestoDto?> GetByIdAsync(int id) => Task.FromResult<PresupuestoDto?>(new PresupuestoDto { Id = id });
            public Task<IEnumerable<PresupuestoDetalleDto>> GetListadoGeneralAsync() => Task.FromResult<IEnumerable<PresupuestoDetalleDto>>(Paged.Items);
            public Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize) => Task.FromResult(Paged);
            public Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync() => Task.FromResult<IEnumerable<PresupuestoDetalleDto>>(Alertas);
            public Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int clienteId) => Task.FromResult<IEnumerable<PresupuestoDetalleDto>>(PorCliente);
            public Task<int> GuardarPresupuestoAsync(CreatePresupuestoDto dto) => Task.FromResult(1);
            public Task<int> GuardarUnificadoAsync(CreatePresupuestoUnificadoDto dto) => Task.FromResult(1);
            public Task<bool> ActualizarPresupuestoAsync(UpdatePresupuestoDto dto) => Task.FromResult(Actualizado);
            public Task<SaldoPresupuestoDto> ObtenerSaldoRestanteAsync(int idPresupuesto) => Task.FromResult(new SaldoPresupuestoDto { SaldoPendiente = Saldo, SaldoAFavor = 0m });
            public Task<bool> EliminarPresupuestoAsync(int idPresupuesto) => Task.FromResult(true);
            public Task<IEnumerable<CuotaDto>> ObtenerCuotasPorPresupuestoIdAsync(int presupuestoId) => Task.FromResult<IEnumerable<CuotaDto>>(Cuotas);
        }

        private static PresupuestoController Crear(StubPresupuestoService svc) =>
            new(svc, new CreatePresupuestoDtoValidator(), new UpdatePresupuestoDtoValidator(), new CreatePresupuestoUnificadoDtoValidator());

        [Fact]
        public async Task GetDetallesPaged_delega_y_devuelve_resultado()
        {
            var svc = new StubPresupuestoService();
            var ctl = Crear(svc);

            var result = await ctl.GetDetallesPagedAsync(1, 10);
            result.Success.Should().BeTrue();
            result.Data!.Items.Should().HaveCount(1);
        }

        [Fact]
        public async Task GetAlertasMesActual_delega_al_service()
        {
            var svc = new StubPresupuestoService();
            var ctl = Crear(svc);

            var result = await ctl.GetAlertasMesActualAsync();
            result.Success.Should().BeTrue();
            result.Data.Should().HaveCount(1);
        }

        [Fact]
        public async Task GetByClienteId_delega_y_devuelve_presupuestos()
        {
            var svc = new StubPresupuestoService();
            var ctl = Crear(svc);

            var result = await ctl.GetByClienteIdAsync(5);
            result.Success.Should().BeTrue();
            result.Data.Should().ContainSingle(p => p.Id == 5);
        }

        [Fact]
        public async Task ObtenerCuotasPorPresupuestoId_delega_al_service()
        {
            var svc = new StubPresupuestoService();
            var ctl = Crear(svc);

            var result = await ctl.ObtenerCuotasPorPresupuestoIdAsync(1);
            result.Success.Should().BeTrue();
            result.Data.Should().ContainSingle(c => c.IdPresupuesto == 1);
        }

        [Fact]
        public async Task ObtenerSaldoRestante_delega_y_devuelve_saldo()
        {
            var svc = new StubPresupuestoService();
            var ctl = Crear(svc);

            var result = await ctl.ObtenerSaldoRestanteAsync(1);
            result.Success.Should().BeTrue();
            result.Data.Should().NotBeNull();
            result.Data!.SaldoPendiente.Should().Be(600m);
            result.Data.SaldoAFavor.Should().Be(0m);
        }

        [Fact]
        public async Task ActualizarUnificado_valido_delega_y_devuelve_Ok()
        {
            var svc = new StubPresupuestoService();
            var ctl = Crear(svc);

            var dto = new UpdatePresupuestoDto
            {
                Id = 1,
                IdCliente = 1,
                Descripcion = "Editado",
                MontoTotal = 2500m,
                MesAviso = 8,
                ValidezDias = 30
            };
            var result = await ctl.ActualizarUnificadoAsync(dto);
            result.Success.Should().BeTrue();
        }

        [Fact]
        public async Task ActualizarUnificado_invalido_devuelve_Fail()
        {
            var svc = new StubPresupuestoService();
            var ctl = Crear(svc);

            var dto = new UpdatePresupuestoDto
            {
                Id = 0, // inválido
                IdCliente = 1,
                Descripcion = "",
                MontoTotal = 0m,
                MesAviso = 0,
                ValidezDias = 0
            };
            var result = await ctl.ActualizarUnificadoAsync(dto);
            result.Success.Should().BeFalse();
        }
    }
}
