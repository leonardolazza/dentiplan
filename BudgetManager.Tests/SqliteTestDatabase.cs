using System;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Base de datos SQLite en memoria, con transacciones reales (a diferencia del
    /// proveedor InMemory de EF, que no las soporta). La conexión se mantiene abierta
    /// mientras viva el fixture: al cerrarla, la base desaparece.
    /// </summary>
    public sealed class SqliteTestDatabase : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<BudgetDbContext> _options;

        public SqliteTestDatabase()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            _options = new DbContextOptionsBuilder<BudgetDbContext>()
                .UseSqlite(_connection)
                .Options;

            using var ctx = CreateContext();
            ctx.Database.EnsureCreated();
        }

        public BudgetDbContext CreateContext() => new BudgetDbContext(_options);

        public void Dispose()
        {
            _connection.Dispose();
        }
    }
}
