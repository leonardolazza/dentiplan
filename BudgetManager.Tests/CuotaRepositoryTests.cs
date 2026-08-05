using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Models.Data;
using BudgetManager.Models.Entities;
using BudgetManager.Repositories.Implementations;
using BudgetManager.Repositories.Interfaces;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Integración SQLite del CuotaRepository: insert, consulta por presupuesto,
    /// y borrado lógico por presupuesto y por cliente.
    /// </summary>
    public class CuotaRepositoryTests
    {
        private static async Task<(int clienteId, int presuId)> Sembrar(BudgetDbContext ctx)
        {
            var clienteId = await new ClienteRepository().InsertAsync(
                new Cliente { Nombre = "Ana", Dni = "111", Activo = true }, ctx);
            var presuId = await new PresupuestoRepository().InsertAsync(new Presupuesto
            {
                IdCliente = clienteId,
                Descripcion = "P1",
                MontoTotal = 1000m,
                Tratamiento = "x",
                Estado = "Pendiente",
                Doctor = "Dr",
                ValidezDias = 15,
                MesAviso = 1,
                Activo = true
            }, ctx);
            return (clienteId, presuId);
        }

        [Fact]
        public async Task Insert_y_GetByPresupuestoId_devuelve_cuotas_del_presupuesto()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var (_, presuId) = await Sembrar(ctx);

            var repo = new CuotaRepository();
            await repo.InsertAsync(new Cuota { IdPresupuesto = presuId, Concepto = "Seña", Monto = 100m, Modalidad = "Efectivo" }, ctx);
            await repo.InsertAsync(new Cuota { IdPresupuesto = presuId, Concepto = "Cuota 1", Monto = 200m, Modalidad = "Transferencia" }, ctx);

            var cuotas = (await repo.GetByPresupuestoIdAsync(presuId, ctx)).ToList();
            cuotas.Should().HaveCount(2);
            cuotas.Should().OnlyContain(c => c.IdPresupuesto == presuId);

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task SoftDeleteByPresupuestoId_oculta_cuotas()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var (_, presuId) = await Sembrar(ctx);

            var repo = new CuotaRepository();
            await repo.InsertAsync(new Cuota { IdPresupuesto = presuId, Concepto = "Seña", Monto = 100m }, ctx);
            await repo.SoftDeleteByPresupuestoIdAsync(presuId, ctx);

            (await repo.GetByPresupuestoIdAsync(presuId, ctx)).Should().BeEmpty();

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task SoftDeleteByClienteId_oculta_cuotas_del_cliente()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var (clienteId, presuId) = await Sembrar(ctx);

            var repo = new CuotaRepository();
            await repo.InsertAsync(new Cuota { IdPresupuesto = presuId, Concepto = "Seña", Monto = 100m }, ctx);
            await repo.SoftDeleteByClienteIdAsync(clienteId, ctx);

            (await repo.GetByPresupuestoIdAsync(presuId, ctx)).Should().BeEmpty();

            await ctx.DisposeAsync();
        }
    }
}
