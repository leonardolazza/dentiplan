using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using FluentAssertions;
using Xunit;
using BudgetManager.Exceptions;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Repositories.Implementations;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Services.Implementations;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Verifica que la unidad de trabajo hace que las escrituras multi-tabla sean atómicas.
    /// Este es el comportamiento que justifica la existencia de IUnitOfWork.
    /// </summary>
    public class PresupuestoServiceTransaccionTests : IDisposable
    {
        private readonly SqliteTestDatabase _db = new();

        private PresupuestoService CrearServicio(
            IPresupuestoRepository? presupuestoRepo = null,
            ICuotaRepository? cuotaRepo = null)
        {
            var uowFactory = new UnitOfWorkFactory(() => _db.CreateContext());

            return new PresupuestoService(
                new ClienteRepository(),
                presupuestoRepo ?? new PresupuestoRepository(),
                new PagoRepository(),
                cuotaRepo ?? new CuotaRepository(),
                uowFactory);
        }

        private static CreatePresupuestoUnificadoDto DtoValido() => new()
        {
            Cliente = new CreateClienteDto
            {
                Nombre = "Ana Gómez",
                Contacto = "1155667788",
                Dni = "30111222"
            },
            Presupuesto = new CreatePresupuestoDto
            {
                Descripcion = "Ortodoncia completa",
                MontoTotal = 300000m,
                MesAviso = 8,
                Tratamiento = "Brackets",
                Estado = "Pendiente",
                Doctor = "Dr. Pérez",
                ValidezDias = 30
            },
            Cuotas = new List<CreateCuotaDto>
            {
                new() { Concepto = "Seña",    Monto = 100000m, Modalidad = "Efectivo",      FechaLimite = DateTime.Today },
                new() { Concepto = "Cuota 1", Monto = 100000m, Modalidad = "Transferencia", FechaLimite = DateTime.Today.AddMonths(1) },
                new() { Concepto = "Cuota 2", Monto = 100000m, Modalidad = "Transferencia", FechaLimite = DateTime.Today.AddMonths(2) }
            }
        };

        [Fact]
        public async Task GuardarUnificado_persiste_cliente_presupuesto_y_cuotas()
        {
            var servicio = CrearServicio();

            int presupuestoId = await servicio.GuardarUnificadoAsync(DtoValido());

            presupuestoId.Should().BeGreaterThan(0);

            await using var ctx = _db.CreateContext();
            (await ctx.Clientes.CountAsync()).Should().Be(1);
            (await ctx.Presupuestos.CountAsync()).Should().Be(1);
            (await ctx.Cuotas.CountAsync()).Should().Be(3);

            var presupuesto = await ctx.Presupuestos.SingleAsync();
            presupuesto.MontoTotal.Should().Be(300000m);
            presupuesto.IdCliente.Should().Be((await ctx.Clientes.SingleAsync()).Id);
        }

        [Fact]
        public async Task GuardarUnificado_revierte_todo_si_falla_al_insertar_una_cuota()
        {
            // El repositorio de cuotas falla en la segunda cuota: el cliente y el
            // presupuesto ya fueron insertados dentro de la misma transacción.
            var cuotaRepo = new CuotaRepositoryQueFallaEnLaSegundaCuota();
            var servicio = CrearServicio(cuotaRepo: cuotaRepo);

            var act = async () => await servicio.GuardarUnificadoAsync(DtoValido());

            await act.Should().ThrowAsync<AppException>();

            // Sin transacción, quedarían un cliente, un presupuesto y una cuota huérfanos.
            await using var ctx = _db.CreateContext();
            (await ctx.Clientes.CountAsync()).Should().Be(0, "la transacción debe revertir el cliente");
            (await ctx.Presupuestos.CountAsync()).Should().Be(0, "la transacción debe revertir el presupuesto");
            (await ctx.Cuotas.CountAsync()).Should().Be(0, "la transacción debe revertir las cuotas");
        }

        [Fact]
        public async Task GuardarUnificado_rechaza_dto_nulo()
        {
            var servicio = CrearServicio();

            var act = async () => await servicio.GuardarUnificadoAsync(null!);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task ActualizarPresupuesto_actualiza_nombre_contacto_y_dni_del_cliente_en_la_misma_transaccion()
        {
            var servicio = CrearServicio();
            int presupuestoId = await servicio.GuardarUnificadoAsync(DtoValido());

            int clienteId;
            await using (var ctx = _db.CreateContext())
            {
                clienteId = (await ctx.Presupuestos.SingleAsync(p => p.Id == presupuestoId)).IdCliente;
            }

            var updateDto = new UpdatePresupuestoDto
            {
                Id = presupuestoId,
                IdCliente = clienteId,
                NuevoNombre = "Ana Gómez de Pérez",
                NuevoContacto = "1199998888",
                NuevoDni = "30999888",
                Descripcion = "Ortodoncia actualizada",
                MontoTotal = 350000m,
                MesAviso = 9,
                Tratamiento = "Brackets cerámicos",
                Estado = "Aceptado",
                Doctor = "Dr. Pérez",
                ValidezDias = 20,
                Cuotas = new List<CreateCuotaDto>
                {
                    new() { Concepto = "Seña", Monto = 150000m, Modalidad = "Efectivo", FechaLimite = DateTime.Today }
                }
            };

            bool ok = await servicio.ActualizarPresupuestoAsync(updateDto);

            ok.Should().BeTrue();
            await using (var ctx = _db.CreateContext())
            {
                var cliente = await ctx.Clientes.SingleAsync(c => c.Id == clienteId);
                cliente.Nombre.Should().Be("Ana Gómez de Pérez");
                cliente.Contacto.Should().Be("1199998888");
                cliente.Dni.Should().Be("30999888");
            }
        }

        [Fact]
        public async Task GuardarUnificado_reutiliza_cliente_existente_cuando_el_dni_ya_esta_registrado_sin_duplicar_paciente()
        {
            var servicio = CrearServicio();

            // 1) Primer presupuesto para Ana Gómez (DNI 30111222)
            int presu1Id = await servicio.GuardarUnificadoAsync(DtoValido());

            // 2) Segundo presupuesto para la misma paciente (mismo DNI, con nuevo teléfono)
            var segundoDto = DtoValido();
            segundoDto.Cliente.Contacto = "1177779999";
            segundoDto.Presupuesto.Descripcion = "Implante molar";
            segundoDto.Presupuesto.MontoTotal = 450000m;

            int presu2Id = await servicio.GuardarUnificadoAsync(segundoDto);

            presu2Id.Should().BeGreaterThan(presu1Id);

            await using var ctx = _db.CreateContext();
            // NO debe haber duplicado el cliente: sigue habiendo 1 solo cliente con los 2 presupuestos asociados
            var clientes = await ctx.Clientes.ToListAsync();
            clientes.Should().ContainSingle("un paciente con el mismo DNI debe reutilizarse, no duplicarse");
            clientes[0].Contacto.Should().Be("1177779999", "si el contacto cambió en el nuevo presupuesto, se actualiza su ficha");

            var presupuestos = await ctx.Presupuestos.ToListAsync();
            presupuestos.Should().HaveCount(2);
            presupuestos.All(p => p.IdCliente == clientes[0].Id).Should().BeTrue(
                "ambos presupuestos deben pertenecer al mismo cliente para unificar su Historia Clínica");
        }

        public void Dispose() => _db.Dispose();

        /// <summary>Doble de prueba: falla al insertar la segunda cuota.</summary>
        private sealed class CuotaRepositoryQueFallaEnLaSegundaCuota : ICuotaRepository
        {
            private readonly CuotaRepository _real = new();
            private int _llamadas;

            public Task<int> InsertAsync(Models.Entities.Cuota cuota, BudgetDbContext? context = null)
            {
                _llamadas++;
                if (_llamadas == 2)
                    throw new RepositoryException("Fallo simulado al insertar la segunda cuota.");

                return _real.InsertAsync(cuota, context);
            }

            public Task<IEnumerable<Models.Entities.Cuota>> GetByPresupuestoIdAsync(int idPresupuesto, BudgetDbContext? context = null)
                => _real.GetByPresupuestoIdAsync(idPresupuesto, context);

            public Task<int> SoftDeleteByPresupuestoIdAsync(int idPresupuesto, BudgetDbContext? context = null)
                => _real.SoftDeleteByPresupuestoIdAsync(idPresupuesto, context);

            public Task<int> SoftDeleteByClienteIdAsync(int idCliente, BudgetDbContext? context = null)
                => _real.SoftDeleteByClienteIdAsync(idCliente, context);
        }
    }
}
