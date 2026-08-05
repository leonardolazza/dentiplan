using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Base de datos SQLite en un archivo temporal único por instancia, con transacciones
    /// reales. A diferencia del proveedor InMemory de EF (que no soporta transacciones), aqui
    /// el motor SQLite real valida el comportamiento atómico. Cada instancia usa un archivo
    /// distinto, de modo que los tests quedan aislados entre si (la variante :memory: de
    /// Microsoft.Data.Sqlite comparte la BD globalmente en el proceso y contamina los conteos).
    /// Al disponer la instancia, se cierra la conexion y se borra el archivo.
    /// </summary>
    public sealed class SqliteTestDatabase : IDisposable
    {
        private readonly string _filePath;
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<BudgetDbContext> _options;

        public SqliteTestDatabase()
        {
            _filePath = Path.Combine(Path.GetTempPath(), $"budgetmgr_test_{Guid.NewGuid():N}.sqlite");
            _connection = new SqliteConnection($"DataSource={_filePath}");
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
            if (File.Exists(_filePath))
            {
                try { File.Delete(_filePath); } catch { /* ignorar si esta en uso */ }
            }
        }
    }
}
