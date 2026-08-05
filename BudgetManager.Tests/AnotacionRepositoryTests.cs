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
    /// Integración SQLite del AnotacionRepository: insert, consulta por cliente,
    /// paginación y borrado lógico en cascada por cliente.
    /// </summary>
    public class AnotacionRepositoryTests
    {
        [Fact]
        public async Task Insert_y_GetByClienteId_devuelve_anotaciones_del_cliente()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();

            var clienteId = await new ClienteRepository().InsertAsync(
                new Cliente { Nombre = "Ana", Dni = "111", Activo = true }, ctx);

            var repo = new AnotacionRepository();
            await repo.InsertAsync(new Anotacion { IdCliente = clienteId, Texto = "Llamar lunes" }, ctx);
            await repo.InsertAsync(new Anotacion { IdCliente = clienteId, Texto = "Enviar presupuesto" }, ctx);
            // anotación de otro cliente (no debe aparecer)
            var otroId = await new ClienteRepository().InsertAsync(
                new Cliente { Nombre = "Bob", Dni = "222", Activo = true }, ctx);
            await repo.InsertAsync(new Anotacion { IdCliente = otroId, Texto = "Otra" }, ctx);

            var notas = (await repo.GetByClienteIdAsync(clienteId, ctx)).ToList();
            notas.Should().HaveCount(2);
            notas.Should().OnlyContain(n => n.IdCliente == clienteId);

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task GetPagedByClienteId_pagina_y_filtra_por_cliente()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var clienteId = await new ClienteRepository().InsertAsync(
                new Cliente { Nombre = "Ana", Dni = "111", Activo = true }, ctx);

            var repo = new AnotacionRepository();
            for (int i = 0; i < 5; i++)
                await repo.InsertAsync(new Anotacion { IdCliente = clienteId, Texto = $"Nota {i}" }, ctx);

            var paged = await repo.GetPagedByClienteIdAsync(clienteId, 1, 3, ctx);
            paged.Items.Should().HaveCount(3);
            paged.TotalCount.Should().Be(5);
            paged.TotalPages.Should().Be(2);

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task SoftDeleteByClienteId_oculta_anotaciones_del_cliente()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var clienteId = await new ClienteRepository().InsertAsync(
                new Cliente { Nombre = "Ana", Dni = "111", Activo = true }, ctx);

            var repo = new AnotacionRepository();
            await repo.InsertAsync(new Anotacion { IdCliente = clienteId, Texto = "A" }, ctx);

            await repo.SoftDeleteByClienteIdAsync(clienteId, ctx);

            var notas = (await repo.GetByClienteIdAsync(clienteId, ctx)).ToList();
            notas.Should().BeEmpty("el borrado lógico oculta las anotaciones");

            await ctx.DisposeAsync();
        }
    }
}
