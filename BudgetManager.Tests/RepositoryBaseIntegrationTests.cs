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
    /// Ejerce RepositoryBase a través de los repositorios concretos contra SQLite en memoria,
    /// validando el ciclo de vida del DbContext (contexto efímero vs. compartido) y el CRUD base.
    /// IMPORTANTE: siempre se pasa el contexto SQLite explícito; si se usara context=null el repo
    /// crearía un BudgetDbContext contra SQL Server Express real (comportamiento de producción).
    /// </summary>
    public class RepositoryBaseIntegrationTests
    {
        [Fact]
        public async Task Insert_GetById_y_SoftDelete_funcionan_con_contexto_efimero()
        {
            using var db = new SqliteTestDatabase();
            var context = db.CreateContext();
            IClienteRepository repo = new ClienteRepository();

            var cliente = new Cliente { Nombre = "Test", Dni = "12345678", Activo = true };
            var id = await repo.InsertAsync(cliente, context);

            var leido = await repo.GetByIdAsync(id, context);
            leido.Should().NotBeNull();
            leido!.Nombre.Should().Be("Test");

            await repo.SoftDeleteAsync(id, context);
            (await repo.GetByIdAsync(id, context)).Should().BeNull();

            await context.DisposeAsync();
        }

        [Fact]
        public async Task Contexto_compartido_entre_repos_no_se_dispose_prematuramente()
        {
            using var db = new SqliteTestDatabase();
            var context = db.CreateContext();

            IClienteRepository clientes = new ClienteRepository();
            IPresupuestoRepository presus = new PresupuestoRepository();

            var cliente = new Cliente { Nombre = "Compartido", Dni = "99999999", Activo = true };
            var clienteId = await clientes.InsertAsync(cliente, context);

            var presu = new Presupuesto
            {
                IdCliente = clienteId,
                Descripcion = "Presu compartido",
                MontoTotal = 1000m,
                Tratamiento = "x",
                Estado = "Pendiente",
                Doctor = "Dr",
                ValidezDias = 15,
                MesAviso = 1,
                Activo = true
            };
            var presuId = await presus.InsertAsync(presu, context);

            // Segunda operación sobre el MISMO contexto: si el base lo hubiera dispuesto, esto fallaría.
            var leido = await presus.GetByIdAsync(presuId, context);
            leido.Should().NotBeNull();
            leido!.IdCliente.Should().Be(clienteId);

            await context.DisposeAsync();
        }

        [Fact]
        public async Task SoftDeleteWhere_borra_en_cascada_por_cliente()
        {
            using var db = new SqliteTestDatabase();
            var context = db.CreateContext();
            IClienteRepository clientes = new ClienteRepository();
            IPresupuestoRepository presus = new PresupuestoRepository();

            var cliente = new Cliente { Nombre = "Cascada", Dni = "88888888", Activo = true };
            var clienteId = await clientes.InsertAsync(cliente, context);
            await presus.InsertAsync(new Presupuesto
            {
                IdCliente = clienteId, Descripcion = "P1", MontoTotal = 100m,
                Tratamiento = "x", Estado = "Pendiente", Doctor = "Dr",
                ValidezDias = 15, MesAviso = 1, Activo = true
            }, context);
            await presus.InsertAsync(new Presupuesto
            {
                IdCliente = clienteId, Descripcion = "P2", MontoTotal = 200m,
                Tratamiento = "x", Estado = "Pendiente", Doctor = "Dr",
                ValidezDias = 15, MesAviso = 1, Activo = true
            }, context);

            var antes = (await presus.GetAllActiveAsync(context)).Count();
            antes.Should().Be(2);

            await presus.SoftDeleteByClienteIdAsync(clienteId, context);

            (await presus.GetAllActiveAsync(context)).Should().BeEmpty();

            await context.DisposeAsync();
        }
    }
}
