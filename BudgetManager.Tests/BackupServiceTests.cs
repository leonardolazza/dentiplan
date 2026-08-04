using System;
using BudgetManager.Services.Implementations;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Tests del BackupService: solo ejercita el armado del destino (servidor, base de datos
    /// y ruta .bak) a partir de la connection string, sin invocar sqlcmd.
    /// </summary>
    public class BackupServiceTests
    {
        [Fact]
        public void BuildBackupTarget_usa_la_connection_string_y_carpeta_Backups()
        {
            var svc = new BackupService();
            var (server, database, bakPath) = svc.BuildBackupTarget();

            // La connection string de la app apunta a .\SQLEXPRESS / BudgetManagerDb.
            server.Should().Be(@".\SQLEXPRESS");
            database.Should().Be("BudgetManagerDb");
            // La ruta debe quedar bajo la carpeta Backups/ junto al ejecutable y con extension .bak.
            bakPath.Should().Contain("Backups");
            bakPath.Should().EndWith(".bak");
            bakPath.Should().Contain("BudgetManagerDb_");
        }
    }
}
