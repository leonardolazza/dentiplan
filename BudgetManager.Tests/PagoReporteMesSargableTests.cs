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
    /// ID-007: GetByMesAnioAsync debe filtrar por rango de fechas (SARGable) y no por
    /// p.FechaPago.Month / .Year, para poder usar el índice de fecha_pago (ID-008).
    /// </summary>
    public class PagoReporteMesSargableTests : IDisposable
    {
        private readonly SqliteTestDatabase _db = new();

        private async Task<int> SembrarPresupuestoAsync()
        {
            await using var ctx = _db.CreateContext();
            var cliente = new Cliente { Nombre = "C", Contacto = "1", Dni = "1", Activo = true };
            ctx.Clientes.Add(cliente);
            await ctx.SaveChangesAsync();
            var p = new Presupuesto { IdCliente = cliente.Id, Descripcion = "P", MontoTotal = 1m, MesAviso = 1, Tratamiento = "T", Estado = "P", Doctor = "D", ValidezDias = 1, Activo = true };
            ctx.Presupuestos.Add(p);
            await ctx.SaveChangesAsync();
            return p.Id;
        }

        private async Task SembrarPagoAsync(int presuId, DateTime fecha, decimal monto)
        {
            await using var ctx = _db.CreateContext();
            ctx.Pagos.Add(new Pago { IdPresupuesto = presuId, MontoPagado = monto, FechaPago = fecha, Activo = true });
            await ctx.SaveChangesAsync();
        }

        [Fact]
        public async Task GetByMesAnio_filtra_por_rango_y_excluye_otro_mes()
        {
            int presu = await SembrarPresupuestoAsync();
            await SembrarPagoAsync(presu, new DateTime(2026, 8, 5), 100m);
            await SembrarPagoAsync(presu, new DateTime(2026, 8, 31), 200m);
            await SembrarPagoAsync(presu, new DateTime(2026, 9, 1), 999m); // otro mes
            await SembrarPagoAsync(presu, new DateTime(2025, 8, 15), 888m); // otro año

            var repo = new PagoRepository();
            var lista = (await repo.GetByMesAnioAsync(8, 2026, _db.CreateContext())).ToList();

            lista.Should().HaveCount(2, "solo los dos pagos de agosto 2026");
            lista.Sum(p => (decimal?)p.MontoPagado).Should().Be(300m);
        }

        [Fact]
        public async Task GetByMesAnio_excluye_pagos_inactivos()
        {
            int presu = await SembrarPresupuestoAsync();
            await SembrarPagoAsync(presu, new DateTime(2026, 8, 5), 100m);
            await SembrarPagoAsync(presu, new DateTime(2026, 8, 6), 50m);
            await using (var ctx = _db.CreateContext())
            {
                var p = await ctx.Pagos.FirstAsync(x => x.MontoPagado == 50m);
                p.Activo = false;
                await ctx.SaveChangesAsync();
            }

            var repo = new PagoRepository();
            var lista = (await repo.GetByMesAnioAsync(8, 2026, _db.CreateContext())).ToList();
            lista.Should().ContainSingle().Which.MontoPagado.Should().Be(100m);
        }

        public void Dispose() => _db.Dispose();
    }
}
