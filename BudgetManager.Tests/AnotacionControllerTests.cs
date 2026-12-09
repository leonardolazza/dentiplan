using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Controllers;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Models.DTOs;
using BudgetManager.Services.Interfaces;
using BudgetManager.Models.Validators;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Tests unitarios del AnotacionController con un stub de IAnotacionService (sin BD).
    /// Verifica validación, delegación y manejo de errores de la capa controller.
    /// </summary>
    public class AnotacionControllerTests
    {
        private sealed class StubAnotacionService : IAnotacionService
        {
            public List<AnotacionDto> Notas = new() { new AnotacionDto { Id = 1, IdCliente = 1, Texto = "nota" } };
            public int IdAgregado = 5;

            public Task<IEnumerable<AnotacionDto>> GetByClienteIdAsync(int clienteId) =>
                Task.FromResult<IEnumerable<AnotacionDto>>(Notas);
            public Task<int> AgregarAnotacionAsync(CreateAnotacionDto dto) => Task.FromResult(IdAgregado);
            public UpdateAnotacionDto? UltimaEdicion;
            public int? UltimoBorrado;
            public Task EditarAnotacionAsync(UpdateAnotacionDto dto) { UltimaEdicion = dto; return Task.CompletedTask; }
            public Task EliminarAnotacionAsync(int id) { UltimoBorrado = id; return Task.CompletedTask; }
        }

        private static AnotacionController Crear(StubAnotacionService svc) =>
            new(svc, new CreateAnotacionDtoValidator());

        [Fact]
        public async Task AgregarAnotacion_valida_y_delega_al_service()
        {
            var svc = new StubAnotacionService();
            var ctl = Crear(svc);

            var result = await ctl.AgregarAnotacionAsync(new CreateAnotacionDto { IdCliente = 1, Texto = "Llamar" });
            result.Success.Should().BeTrue();
            result.Data.Should().Be(svc.IdAgregado);
        }

        [Fact]
        public async Task AgregarAnotacion_sin_texto_devuelve_Fail()
        {
            var svc = new StubAnotacionService();
            var ctl = Crear(svc);

            var result = await ctl.AgregarAnotacionAsync(new CreateAnotacionDto { IdCliente = 1, Texto = "" });
            result.Success.Should().BeFalse();
        }

        [Fact]
        public async Task GetByClienteId_id_valido_delega_y_devuelve_notas()
        {
            var svc = new StubAnotacionService();
            var ctl = Crear(svc);

            var result = await ctl.GetByClienteIdAsync(1);
            result.Success.Should().BeTrue();
            result.Data.Should().HaveCount(1);
        }

        [Fact]
        public async Task GetByClienteId_id_cero_devuelve_Fail()
        {
            // ID-013: criterio unificado con los demas controladores -> id <= 0 es invalido.
            var svc = new StubAnotacionService();
            var ctl = Crear(svc);

            var result = await ctl.GetByClienteIdAsync(0);
            result.Success.Should().BeFalse();
        }

        [Fact]
        public async Task GetByClienteId_id_negativo_devuelve_Fail()
        {
            var svc = new StubAnotacionService();
            var ctl = Crear(svc);

            var result = await ctl.GetByClienteIdAsync(-5);
            result.Success.Should().BeFalse();
        }
    }
}
