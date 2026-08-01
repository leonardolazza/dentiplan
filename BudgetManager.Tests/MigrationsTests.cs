using System;
using System.Linq;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Guardas de la fase #4 (migraciones + appsettings):
    /// - el modelo del DbContext debe compilar (cualquier cambio en OnModelCreating que
    ///   rompa el modelo falla aqui, y advertiria de una migracion pendiente);
    /// - la migracion InitialCreate debe existir en el ensamblado (nadie la borro);
    /// - DatabaseConfig debe devolver siempre una connection string (archivo o fallback).
    /// </summary>
    public class MigrationsTests
    {
        [Fact]
        public void ModeloDelContexto_compila_y_tiene_los_5_dbSets()
        {
            // Conexion SQLite en memoria para forzar la construccion del modelo sin SQL Server.
            using var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            var options = new DbContextOptionsBuilder<BudgetDbContext>()
                .UseSqlite(connection)
                .Options;

            using var context = new BudgetDbContext(options);

            // Acceder a Model fuerza la construccion del modelo (OnModelCreating).
            var model = context.Model;
            model.Should().NotBeNull();

            var entityTypes = model.GetEntityTypes().Select(t => t.ClrType.Name).ToList();
            entityTypes.Should().Contain(new[] { "Cliente", "Presupuesto", "Cuota", "Pago", "Anotacion" });
        }

        [Fact]
        public void Migracion_InitialCreate_existe_en_el_ensamblado()
        {
            var assembly = typeof(BudgetDbContext).Assembly;
            var tiposMigracion = assembly.GetTypes()
                .Where(t => t.Namespace == "BudgetManager.Migrations")
                .Select(t => t.Name)
                .ToList();

            tiposMigracion.Should().Contain("InitialCreate",
                "la migracion inicial no debe faltar; si se borra, Migrate() recrearia las tablas");
        }

        [Fact]
        public void DatabaseConfig_devuelve_connection_string_no_vacia()
        {
            // Con o sin appsettings.json, el fallback garantiza una cadena valida.
            var cs = DatabaseConfig.ConnectionString;
            cs.Should().NotBeNullOrWhiteSpace();
            cs.Should().Contain("SQLEXPRESS", "la conexion apunta a la instancia local de SQL Server Express");
            cs.Should().Contain("BudgetManagerDb", "la base es BudgetManagerDb");
        }
    }
}
