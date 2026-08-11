using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Regression del arranque en instalacion fresca: Program.cs debe hacer Migrate() directo
    /// (sin CanConnect previo), porque en SQLite sobre una BD nueva inexistente CanConnect()
    /// devuelve false y la app cerraba con "No se pudo conectar" en la primera ejecucion
    /// (bug reportado en PC de usuario ajeno).
    /// </summary>
    public class StartupFreshDbRegressionTests
    {
        [Fact]
        public void Arranque_fresco_sin_bd_existente_crea_y_migra_la_base()
        {
            var dbPath = Path.Combine(Path.GetTempPath(), $"bm_diag_{Guid.NewGuid():N}.db");
            try
            {
                var options = new DbContextOptionsBuilder<BudgetDbContext>()
                    .UseSqlite($"Data Source={dbPath}")
                    .Options;

                // Reproduce el path de Program.cs tras el fix: Migrate() directo (sin CanConnect previo).
                using (var ctx = new BudgetDbContext(options))
                {
                    ctx.Database.Migrate();
                }

                // En arranque correcto, una BD nueva debe poder inicializarse (Migrate crea el archivo).
                // Si se usara CanConnect() antes, devolveria false sobre BD inexistente y la app
                // cerraria con "No se pudo conectar" en la primera ejecucion (ver PC de usuario arijd).
                File.Exists(dbPath).Should().BeTrue(
                    "una instalacion fresca debe poder crear la BD; si CanConnect() da false, " +
                    "Program.cs cierra la app con error enganoso");
            }
            finally
            {
                try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { /* ignore */ }
            }
        }
    }
}
