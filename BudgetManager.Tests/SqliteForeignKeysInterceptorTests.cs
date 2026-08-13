using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-027: SQLite no habilita foreign_keys por defecto y EF Core tampoco lo hace.
    /// El SqliteForeignKeysInterceptor debe emitir PRAGMA foreign_keys = ON en cada conexion
    /// abierta; sin eso, el DeleteBehavior.Restrict del modelo no se aplica a nivel motor.
    /// </summary>
    public class SqliteForeignKeysInterceptorTests
    {
        [Fact]
        public async Task Interceptor_activa_foreign_keys_en_la_conexion()
        {
            var file = Path.Combine(Path.GetTempPath(), $"budgetmgr_fk_{Guid.NewGuid():N}.sqlite");
            try
            {
                var options = new DbContextOptionsBuilder<BudgetDbContext>()
                    .UseSqlite($"DataSource={file}")
                    .AddInterceptors(new SqliteForeignKeysInterceptor())
                    .Options;

                await using var ctx = new BudgetDbContext(options);
                await ctx.Database.EnsureCreatedAsync();

                var conn = (SqliteConnection)ctx.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open)
                    await conn.OpenAsync();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "PRAGMA foreign_keys;";
                var valor = Convert.ToInt64(await cmd.ExecuteScalarAsync());

                valor.Should().Be(1, "el interceptor debe habilitar las FKs por conexion");
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                try { if (File.Exists(file)) File.Delete(file); } catch { }
            }
        }

        // Nota: no hay control negativo ("sin interceptor -> pragma 0") porque el pool de
        // Microsoft.Data.Sqlite reutiliza conexiones dentro del mismo proceso de test y una
        // conexion ya tocada por el interceptor vuelve con foreign_keys=1. Seria un test flaky.
    }
}
