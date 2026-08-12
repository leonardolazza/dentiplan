using System;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-008: la migración que crea los índices IX_Pagos_fecha_pago e IX_Presupuestos_mes_aviso
    /// debe aplicarse correctamente con Migrate() (el path real de producción en Program.cs).
    /// </summary>
    public class IndicesMigracionTests
    {
        [Fact]
        public void Migrate_crea_los_indices_de_fecha_pago_y_mes_aviso()
        {
            var dbPath = Path.Combine(Path.GetTempPath(), $"bm_idx_{Guid.NewGuid():N}.db");
            try
            {
                var options = new DbContextOptionsBuilder<BudgetDbContext>()
                    .UseSqlite($"Data Source={dbPath}").Options;
                using (var ctx = new BudgetDbContext(options))
                    ctx.Database.Migrate();

                File.Exists(dbPath).Should().BeTrue("Migrate() debe materializar el .db");

                using var conn = new SqliteConnection($"Data Source={dbPath}");
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='index' AND " +
                                  "(name='IX_Pagos_fecha_pago' OR name='IX_Presupuestos_mes_aviso')";
                var indices = new System.Collections.Generic.List<string>();
                using var r = cmd.ExecuteReader();
                while (r.Read()) indices.Add(r.GetString(0));

                indices.Should().Contain("IX_Pagos_fecha_pago");
                indices.Should().Contain("IX_Presupuestos_mes_aviso");
            }
            finally
            {
                try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { }
            }
        }
    }
}
