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
    /// Tests unitarios del ClienteController con un stub de IClienteService (sin BD).
    /// Verifica validación, delegación al servicio y manejo de errores de la capa controller.
    /// </summary>
    public class ClienteControllerTests
    {
        private sealed class StubClienteService : IClienteService
        {
            public bool Existe = true;
            public bool Eliminado = true;
            public int IdCreado = 7;
            public List<ClienteDto> Listado = new() { new ClienteDto { Id = 1, Nombre = "Ana" } };

            public Task<ClienteDto?> GetByIdAsync(int id) =>
                Task.FromResult(Existe ? new ClienteDto { Id = id, Nombre = "Ana" } : null);
            public Task<ClienteDto?> GetByDniAsync(string dni) =>
                Task.FromResult(Existe ? new ClienteDto { Id = 1, Nombre = "Ana", Dni = dni, Contacto = "11" } : null);
            public Task<IEnumerable<ClienteDto>> GetAllActiveAsync() =>
                Task.FromResult<IEnumerable<ClienteDto>>(Listado);
            public Task<int> GuardarClienteAsync(CreateClienteDto dto) => Task.FromResult(IdCreado);
            public Task<int> ModificarDniClienteAsync(int idCliente, string nuevoDni) => Task.FromResult(1);
            public Task<bool> EliminarClienteCascadaAsync(int idCliente) => Task.FromResult(Eliminado);
        }

        private static ClienteController Crear(StubClienteService svc) =>
            new(svc, new CreateClienteDtoValidator(), new UpdateClienteDniDtoValidator());

        [Fact]
        public async Task CrearCliente_valido_delega_y_devuelve_Ok()
        {
            var svc = new StubClienteService();
            var ctl = Crear(svc);

            var result = await ctl.CrearClienteAsync(new CreateClienteDto { Nombre = "Ana", Contacto = "11", Dni = "30111222" });
            result.Success.Should().BeTrue();
            result.Data.Should().Be(svc.IdCreado);
        }

        [Fact]
        public async Task CrearCliente_invalido_devuelve_Fail_sin_llamar_service()
        {
            var svc = new StubClienteService { IdCreado = 0 };
            var ctl = Crear(svc);

            var result = await ctl.CrearClienteAsync(new CreateClienteDto { Nombre = "", Contacto = "11", Dni = "123" });
            result.Success.Should().BeFalse();
        }

        [Fact]
        public async Task GetById_cliente_inexistente_devuelve_Fail()
        {
            var svc = new StubClienteService { Existe = false };
            var ctl = Crear(svc);

            var result = await ctl.GetByIdAsync(999);
            result.Success.Should().BeFalse();
        }

        [Fact]
        public async Task GetById_cero_devuelve_Fail_por_validacion_previa()
        {
            var svc = new StubClienteService();
            var ctl = Crear(svc);

            var result = await ctl.GetByIdAsync(0);
            result.Success.Should().BeFalse();
        }

        [Fact]
        public async Task EliminarClienteCascada_exito_devuelve_Ok()
        {
            var svc = new StubClienteService { Eliminado = true };
            var ctl = Crear(svc);

            var result = await ctl.EliminarClienteCascadaAsync(1);
            result.Success.Should().BeTrue();
        }

        [Fact]
        public async Task EliminarClienteCascada_id_invalido_devuelve_Fail()
        {
            var svc = new StubClienteService();
            var ctl = Crear(svc);

            var result = await ctl.EliminarClienteCascadaAsync(0);
            result.Success.Should().BeFalse();
        }
    }
}
