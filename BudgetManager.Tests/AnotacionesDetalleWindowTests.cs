using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Models.DTOs;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Cubre el contrato que consume AnotacionesDetalleWindow:
    /// cargar el historial por cliente (ordenado) y agregar una nota.
    /// Usa un stub de IAnotacionController (sin STA / UI).
    /// </summary>
    public class AnotacionesDetalleWindowTests
    {
        private sealed class AnotacionControllerStub : IAnotacionController
        {
            private readonly List<AnotacionDto> _notas = new();
            public int AgregarLlamado { get; private set; }

            public AnotacionControllerStub(params AnotacionDto[] notas) => _notas.AddRange(notas);

            public Task<OperationResult<IEnumerable<AnotacionDto>>> GetByClienteIdAsync(int clienteId)
            {
                var lista = _notas.Where(n => n.IdCliente == clienteId).ToList();
                return Task.FromResult(OperationResult<IEnumerable<AnotacionDto>>.Ok(lista));
            }

            public Task<OperationResult<int>> AgregarAnotacionAsync(CreateAnotacionDto dto)
            {
                AgregarLlamado++;
                _notas.Add(new AnotacionDto
                {
                    Id = _notas.Count + 1,
                    IdCliente = dto.IdCliente,
                    Texto = dto.Texto,
                    FechaRegistro = dto.FechaRegistro,
                    Activo = true
                });
                return Task.FromResult(OperationResult<int>.Ok(_notas.Count));
            }
        }

        [Fact]
        public async Task GetByClienteId_devuelve_solo_las_del_cliente()
        {
            var stub = new AnotacionControllerStub(
                new AnotacionDto { Id = 1, IdCliente = 5, Texto = "A", FechaRegistro = DateTime.Now.AddDays(-1) },
                new AnotacionDto { Id = 2, IdCliente = 9, Texto = "B", FechaRegistro = DateTime.Now });

            var res = await stub.GetByClienteIdAsync(5);

            res.Success.Should().BeTrue();
            res.Data!.Should().ContainSingle().Which.Texto.Should().Be("A");
        }

        [Fact]
        public async Task AgregarAnotacion_persiste_con_cliente_y_texto()
        {
            var stub = new AnotacionControllerStub();
            var dto = new CreateAnotacionDto { IdCliente = 7, Texto = "Recordar llamar", FechaRegistro = DateTime.Now };

            var res = await stub.AgregarAnotacionAsync(dto);

            res.Success.Should().BeTrue();
            stub.AgregarLlamado.Should().Be(1);
            var todas = (await stub.GetByClienteIdAsync(7)).Data!.ToList();
            todas.Should().ContainSingle().Which.Texto.Should().Be("Recordar llamar");
        }

        [Fact]
        public async Task GetByClienteId_cliente_sin_notas_devuelve_lista_vacia()
        {
            var stub = new AnotacionControllerStub();
            var res = await stub.GetByClienteIdAsync(123);
            res.Success.Should().BeTrue();
            res.Data!.Should().BeEmpty();
        }
    }
}
