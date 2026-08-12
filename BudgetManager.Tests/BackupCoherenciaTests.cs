using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using BudgetManager.Services.Implementations;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-005: el backup debe ser coherente con SQLite aunque haya transacciones confirmadas
    /// aún en el WAL. Se escriben pagos reales en una BD (modo WAL), se genera el backup y se
    /// restaura el .db copiado a una BD nueva para confirmar que los pagos persisten.
    /// </summary>
    public class BackupCoherenciaTests : IDisposable
    {
        private readonly string _dirOrigen = Path.Combine(Path.GetTempPath(), "bm_bkcoh_src_" + Guid.NewGuid().ToString("N"));
        private readonly string _dirBackup = Path.Combine(Path.GetTempPath(), "bm_bkcoh_bk_" + Guid.NewGuid().ToString("N"));

        public BackupCoherenciaTests()
        {
            Directory.CreateDirectory(_dirOrigen);
            Directory.CreateDirectory(_dirBackup);
        }

        private string DbOrigen => Path.Combine(_dirOrigen, "BudgetManager.db");

        private async Task SembrarPagosAsync()
        {
            var cs = $"Data Source={DbOrigen}";
            var options = new DbContextOptionsBuilder<BudgetDbContext>().UseSqlite(cs).Options;
            using var ctx = new BudgetDbContext(options);
            ctx.Database.EnsureCreated();

            // Forzar modo WAL para ejercitar el escenario del hallazgo.
            using var conn = ctx.Database.GetDbConnection();
            await conn.OpenAsync();
            using var pragma = conn.CreateCommand();
            pragma.CommandText = "PRAGMA journal_mode=WAL;";
            await pragma.ExecuteNonQueryAsync();

            var cliente = new Models.Entities.Cliente { Nombre = "Cli", Contacto = "11", Dni = "1", Activo = true };
            ctx.Clientes.Add(cliente);
            await ctx.SaveChangesAsync();

            var presu = new Models.Entities.Presupuesto
            {
                IdCliente = cliente.Id,
                Descripcion = "P",
                MontoTotal = 1000m,
                MesAviso = 8,
                Tratamiento = "T",
                Estado = "Pendiente",
                Doctor = "D",
                ValidezDias = 30,
                Activo = true
            };
            ctx.Presupuestos.Add(presu);
            await ctx.SaveChangesAsync();

            ctx.Pagos.Add(new Models.Entities.Pago { IdPresupuesto = presu.Id, MontoPagado = 250m, FechaPago = DateTime.Today, Activo = true });
            ctx.Pagos.Add(new Models.Entities.Pago { IdPresupuesto = presu.Id, MontoPagado = 300m, FechaPago = DateTime.Today, Activo = true });
            await ctx.SaveChangesAsync();
            await ctx.DisposeAsync();
        }

        private int ContarPagosEn(string dbPath)
        {
            var options = new DbContextOptionsBuilder<BudgetDbContext>().UseSqlite($"Data Source={dbPath}").Options;
            using var ctx = new BudgetDbContext(options);
            return ctx.Pagos.Count();
        }

        [Fact]
        public async Task BackupNowAsync_restaura_pagos_confirmados_incluyendo_WAL()
        {
            await SembrarPagosAsync();

            var svc = new BackupService(dbSourcePath: DbOrigen, backupsDir: _dirBackup);
            var resultado = await svc.BackupNowAsync();
            resultado.Success.Should().BeTrue();

            var copias = Directory.GetFiles(_dirBackup, "BudgetManager_*.db");
            copias.Should().ContainSingle();

            // Restaurar: abrir el .db copiado en una BD nueva (no el de origen).
            string restaurada = Path.Combine(Path.GetTempPath(), "bm_bkcoh_restore_" + Guid.NewGuid().ToString("N") + ".sqlite");
            File.Copy(copias[0], restaurada, overwrite: true);

            ContarPagosEn(restaurada).Should().Be(2, "el backup debe incluir los pagos confirmados (aún en WAL)");
        }

        public void Dispose()
        {
            try { Directory.Delete(_dirOrigen, true); } catch { /* ignore */ }
            try { Directory.Delete(_dirBackup, true); } catch { /* ignore */ }
        }
    }
}
