using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Smoke test del path real de arranque de la app: Program.cs hace
    /// "new BudgetDbContext().Database.Migrate()" sobre SQLite. Este test reproduce
    /// ese camino contra un archivo .db temporal y verifica que la migracion crea el
    /// archivo y las 5 tablas (Clientes, Presupuestos, Cuotas, Pagos, Anotaciones).
    /// No toca la base de datos real del usuario.
    /// </summary>
    public class SqliteMigrateSmokeTests
    {
        [Fact]
        public void Migrate_sobre_sqlite_crea_archivo_y_tablas()
        {
            var dbPath = Path.Combine(Path.GetTempPath(), $"bm_smoke_{Guid.NewGuid():N}.db");
            try
            {
                var options = new DbContextOptionsBuilder<BudgetDbContext>()
                    .UseSqlite($"Data Source={dbPath}")
                    .Options;

                using (var ctx = new BudgetDbContext(options))
                {
                    ctx.Database.Migrate();
                }

                File.Exists(dbPath).Should().BeTrue("Migrate() debe materializar el archivo .db");

                // Validar que las tablas existen consultando el esquema via SQLite.
                using var connection = new SqliteConnection($"Data Source={dbPath}");
                connection.Open();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name IN " +
                                  "('Clientes','Presupuestos','Cuotas','Pagos','Anotaciones')";
                using var reader = cmd.ExecuteReader();
                var tablas = new System.Collections.Generic.List<string>();
                while (reader.Read())
                    tablas.Add(reader.GetString(0));

                tablas.Should().BeEquivalentTo(
                    new[] { "Clientes", "Presupuestos", "Cuotas", "Pagos", "Anotaciones" },
                    "la migracion inicial debe crear las 5 tablas del dominio");
            }
            finally
            {
                try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { /* ignore */ }
            }
        }
    }
}
