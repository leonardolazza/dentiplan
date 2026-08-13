using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using BudgetManager.Models.Entities;
using BudgetManager.Repositories.Implementations;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-029: todas las rutas de borrado en cascada de cliente (los SoftDeleteByClienteIdAsync
    /// de los repositorios) deben desactivar lo mismo que el cascade centralizado del DbContext:
    /// Presupuestos + Cuotas + Pagos + Anotaciones, tocando solo las filas Activo=true.
    /// </summary>
    public class CascadaClienteUnificadaTests : IDisposable
    {
        private readonly SqliteTestDatabase _db = new();

        private async Task<(int clienteId, int presupuestoId, int pagoId, int cuotaId, int anotacionId)> SembrarAsync()
        {
            await using var ctx = _db.CreateContext();
            var cliente = new Cliente { Nombre = "Cascada", Contacto = "1", Dni = "1", Activo = true };
            ctx.Clientes.Add(cliente);
            await ctx.SaveChangesAsync();

            var presu = new Presupuesto
            {
                IdCliente = cliente.Id, Descripcion = "P", MontoTotal = 100m, MesAviso = 1,
                Tratamiento = "T", Estado = "P", Doctor = "D", ValidezDias = 15, Activo = true
            };
            ctx.Presupuestos.Add(presu);
            await ctx.SaveChangesAsync();

            var pago = new Pago { IdPresupuesto = presu.Id, MontoPagado = 50m, FechaPago = DateTime.Today, Activo = true };
            var cuota = new Cuota { IdPresupuesto = presu.Id, Concepto = "C1", FechaLimite = DateTime.Today, Monto = 50m, Modalidad = "Mensual", Activo = true };
            var anot = new Anotacion { IdCliente = cliente.Id, Texto = "nota", FechaRegistro = DateTime.Today, Activo = true };
            ctx.Pagos.Add(pago);
            ctx.Cuotas.Add(cuota);
            ctx.Anotaciones.Add(anot);
            await ctx.SaveChangesAsync();

            return (cliente.Id, presu.Id, pago.Id, cuota.Id, anot.Id);
        }

        [Fact]
        public async Task SoftDeleteCliente_DesactivaAnotaciones_Y_Cuotas_Y_Pagos()
        {
            var (clienteId, presupuestoId, pagoId, cuotaId, anotacionId) = await SembrarAsync();

            await using (var ctx = _db.CreateContext())
            {
                // Ruta de repositorios (ID-029): cada repo desactiva su parte con ExecuteUpdate.
                await new PresupuestoRepository().SoftDeleteByClienteIdAsync(clienteId, ctx);
                await new CuotaRepository().SoftDeleteByClienteIdAsync(clienteId, ctx);
                await new PagoRepository().SoftDeleteByClienteIdAsync(clienteId, ctx);
                await new AnotacionRepository().SoftDeleteByClienteIdAsync(clienteId, ctx);
                await new ClienteRepository().SoftDeleteAsync(clienteId, ctx);
            }

            await using (var ctx = _db.CreateContext())
            {
                (await ctx.Clientes.IgnoreQueryFilters().FirstAsync(c => c.Id == clienteId)).Activo.Should().BeFalse();
                (await ctx.Presupuestos.IgnoreQueryFilters().FirstAsync(p => p.Id == presupuestoId)).Activo.Should().BeFalse();
                (await ctx.Cuotas.IgnoreQueryFilters().FirstAsync(c => c.Id == cuotaId)).Activo.Should().BeFalse();
                (await ctx.Pagos.IgnoreQueryFilters().FirstAsync(p => p.Id == pagoId)).Activo.Should().BeFalse();
                (await ctx.Anotaciones.IgnoreQueryFilters().FirstAsync(a => a.Id == anotacionId)).Activo.Should().BeFalse();
            }
        }

        [Fact]
        public async Task SoftDeleteCliente_NoDejaHuerfanos()
        {
            var (clienteId, _, _, _, _) = await SembrarAsync();

            await using (var ctx = _db.CreateContext())
            {
                var cliente = await ctx.Clientes.FindAsync(clienteId);
                ctx.Remove(cliente!); // cascade centralizado del DbContext
                await ctx.SaveChangesAsync();
            }

            await using (var ctx = _db.CreateContext())
            {
                var pagos = await new PagoRepository().GetByClienteIdAsync(clienteId, ctx);
                pagos.Should().BeEmpty("tras borrar el cliente no deben quedar pagos visibles");
            }
        }

        [Fact]
        public async Task SoftDeleteByClienteId_NoToca_filas_de_otro_cliente()
        {
            var (clienteId, _, _, _, _) = await SembrarAsync();

            int otroPagoId;
            await using (var ctx = _db.CreateContext())
            {
                var otro = new Cliente { Nombre = "Otro", Contacto = "2", Dni = "2", Activo = true };
                ctx.Clientes.Add(otro);
                await ctx.SaveChangesAsync();
                var p = new Presupuesto
                {
                    IdCliente = otro.Id, Descripcion = "X", MontoTotal = 10m, MesAviso = 1,
                    Tratamiento = "T", Estado = "P", Doctor = "D", ValidezDias = 15, Activo = true
                };
                ctx.Presupuestos.Add(p);
                await ctx.SaveChangesAsync();
                var pago = new Pago { IdPresupuesto = p.Id, MontoPagado = 7m, FechaPago = DateTime.Today, Activo = true };
                ctx.Pagos.Add(pago);
                await ctx.SaveChangesAsync();
                otroPagoId = pago.Id;
            }

            await using (var ctx = _db.CreateContext())
            {
                await new PagoRepository().SoftDeleteByClienteIdAsync(clienteId, ctx);
            }

            await using (var ctx = _db.CreateContext())
            {
                (await ctx.Pagos.IgnoreQueryFilters().FirstAsync(p => p.Id == otroPagoId)).Activo
                    .Should().BeTrue("el pago de otro cliente no debe tocarse");
            }
        }

        public void Dispose() => _db.Dispose();
    }
}
