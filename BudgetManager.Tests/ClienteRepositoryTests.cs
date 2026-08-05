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
    /// Integración SQLite del ClienteRepository: insert, get by id, get all active,
    /// update y soft delete.
    /// </summary>
    public class ClienteRepositoryTests
    {
        [Fact]
        public async Task Insert_GetById_y_GetAllActive_funcionan()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var repo = new ClienteRepository();

            var id = await repo.InsertAsync(new Cliente { Nombre = "Ana", Dni = "111", Activo = true }, ctx);

            var leido = await repo.GetByIdAsync(id, ctx);
            leido.Should().NotBeNull();
            leido!.Nombre.Should().Be("Ana");

            (await repo.GetAllActiveAsync(ctx)).Should().ContainSingle(c => c.Id == id);

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task Update_modifica_datos_del_cliente()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var repo = new ClienteRepository();

            var id = await repo.InsertAsync(new Cliente { Nombre = "Ana", Dni = "111", Activo = true }, ctx);
            var cliente = await repo.GetByIdAsync(id, ctx);
            cliente!.Nombre = "Ana Gómez";
            cliente.Dni = "999";

            await repo.UpdateAsync(cliente, ctx);

            var actualizado = await repo.GetByIdAsync(id, ctx);
            actualizado!.Nombre.Should().Be("Ana Gómez");
            actualizado.Dni.Should().Be("999");

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task SoftDelete_oculta_el_cliente_en_GetAllActive()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var repo = new ClienteRepository();

            var id = await repo.InsertAsync(new Cliente { Nombre = "Ana", Dni = "111", Activo = true }, ctx);
            await repo.SoftDeleteAsync(id, ctx);

            (await repo.GetByIdAsync(id, ctx)).Should().BeNull();
            (await repo.GetAllActiveAsync(ctx)).Should().NotContain(c => c.Id == id);

            await ctx.DisposeAsync();
        }

        [Fact]
        public async Task GetPaged_devuelve_pagina_correcta()
        {
            using var db = new SqliteTestDatabase();
            var ctx = db.CreateContext();
            var repo = new ClienteRepository();
            for (int i = 0; i < 5; i++)
                await repo.InsertAsync(new Cliente { Nombre = $"C{i}", Dni = $"10{i}", Activo = true }, ctx);

            var paged = await repo.GetPagedAsync(1, 2, ctx);
            paged.Items.Should().HaveCount(2);
            paged.TotalCount.Should().Be(5);

            await ctx.DisposeAsync();
        }
    }
}
