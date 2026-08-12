using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using BudgetManager.Models.Entities;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-009: el soft-delete en cascada debe usar ExecuteUpdate (sin materializar entidades) y
    /// solo afectar las filas Activas, dejando intactas las ya inactivas.
    /// </summary>
    public class SoftDeleteCascadeTests : IDisposable
    {
        private readonly SqliteTestDatabase _db = new();

        private async Task<(int clienteId, int presuActivo, int presuInactivo)> SembrarAsync()
        {
            await using var ctx = _db.CreateContext();
            var cliente = new Cliente { Nombre = "C", Contacto = "1", Dni = "1", Activo = true };
            ctx.Clientes.Add(cliente);
            await ctx.SaveChangesAsync();

            var pAct = new Presupuesto { IdCliente = cliente.Id, Descripcion = "A", MontoTotal = 1m, MesAviso = 1, Tratamiento = "T", Estado = "P", Doctor = "D", ValidezDias = 1, Activo = true };
            var pInact = new Presupuesto { IdCliente = cliente.Id, Descripcion = "I", MontoTotal = 1m, MesAviso = 1, Tratamiento = "T", Estado = "P", Doctor = "D", ValidezDias = 1, Activo = false };
            ctx.Presupuestos.AddRange(pAct, pInact);
            await ctx.SaveChangesAsync();

            ctx.Pagos.Add(new Pago { IdPresupuesto = pAct.Id, MontoPagado = 10m, FechaPago = DateTime.Today, Activo = true });
            ctx.Pagos.Add(new Pago { IdPresupuesto = pInact.Id, MontoPagado = 20m, FechaPago = DateTime.Today, Activo = false });
            await ctx.SaveChangesAsync();

            return (cliente.Id, pAct.Id, pInact.Id);
        }

        [Fact]
        public async Task SoftDeleteCliente_desactiva_solo_las_filas_activas()
        {
            var (clienteId, presuActivo, presuInactivo) = await SembrarAsync();

            await using (var ctx = _db.CreateContext())
            {
                var cliente = await ctx.Clientes.FindAsync(clienteId);
                ctx.Remove(cliente!); // dispara ApplySoftDeleteCascade
                await ctx.SaveChangesAsync();
            }

            await using (var ctx = _db.CreateContext())
            {
                (await ctx.Clientes.IgnoreQueryFilters().FirstAsync(c => c.Id == clienteId)).Activo.Should().BeFalse();
                (await ctx.Presupuestos.IgnoreQueryFilters().FirstAsync(p => p.Id == presuActivo)).Activo.Should().BeFalse("el presupuesto activo debe desactivarse");
                (await ctx.Presupuestos.IgnoreQueryFilters().FirstAsync(p => p.Id == presuInactivo)).Activo.Should().BeFalse("ya estaba inactivo; debe quedar inactivo");
                // El pago del presupuesto inactivo NO debe tocarse (ya estaba inactivo).
                var pagoInactivo = await ctx.Pagos.IgnoreQueryFilters().FirstAsync(p => p.MontoPagado == 20m);
                pagoInactivo.Activo.Should().BeFalse("ya estaba inactivo; no debe cambiar");
                var pagoActivo = await ctx.Pagos.IgnoreQueryFilters().FirstAsync(p => p.MontoPagado == 10m);
                pagoActivo.Activo.Should().BeFalse("el pago activo del presupuesto activo debe desactivarse");
            }
        }

        public void Dispose() => _db.Dispose();
    }
}
