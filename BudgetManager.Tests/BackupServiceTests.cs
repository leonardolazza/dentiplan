using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Services.Implementations;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Tests del BackupService (SQLite): el backup copia el archivo .db a Backups/ con
    /// timestamp y genera un instructivo .txt. Se prueba el armado de la ruta y la copia
    /// real a un archivo fuente temporal aislado.
    /// </summary>
    public class BackupServiceTests
    {
        [Fact]
        public void BuildBackupTarget_apunta_a_Backups_con_extension_db_y_timestamp()
        {
            var destino = Path.Combine(Path.GetTempPath(), "bm_bak_" + Guid.NewGuid().ToString("N"));
            try
            {
                var svc = new BackupService(dbSourcePath: Path.GetTempFileName(), backupsDir: destino);
                var ruta = svc.BuildBackupTarget();

                ruta.Should().EndWith(".db");
                ruta.Should().Contain("BudgetManager_");
            }
            finally
            {
                try { Directory.Delete(destino, true); } catch { /* ignore */ }
            }
        }

        [Fact]
        public async Task BackupNowAsync_copia_el_db_y_escribe_instructivo()
        {
            var dirFuente = Path.Combine(Path.GetTempPath(), "bm_bak_src_" + Guid.NewGuid().ToString("N"));
            var dirDestino = Path.Combine(Path.GetTempPath(), "bm_bak_dst_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dirFuente);
            Directory.CreateDirectory(dirDestino);
            var dbFuente = Path.Combine(dirFuente, "BudgetManager.db");
            await File.WriteAllTextAsync(dbFuente, "contenido-simulado-de-sqlite");

            try
            {
                var svc = new BackupService(dbSourcePath: dbFuente, backupsDir: dirDestino);
                var resultado = await svc.BackupNowAsync();

                resultado.Success.Should().BeTrue();
                resultado.Message.Should().Contain(dirDestino);

                var copias = Directory.GetFiles(dirDestino, "BudgetManager_*.db");
                copias.Should().ContainSingle("debe haber exactamente un .db copiado");
                (await File.ReadAllTextAsync(copias[0])).Should().Be("contenido-simulado-de-sqlite");

                var instructivo = Path.ChangeExtension(copias[0], ".txt");
                File.Exists(instructivo).Should().BeTrue("debe generar el instructivo .txt");
            }
            finally
            {
                try { Directory.Delete(dirFuente, true); } catch { /* ignore */ }
                try { Directory.Delete(dirDestino, true); } catch { /* ignore */ }
            }
        }

        [Fact]
        public async Task BackupNowAsync_falla_si_no_existe_el_db()
        {
            var dirDestino = Path.Combine(Path.GetTempPath(), "bm_bak_ndst_" + Guid.NewGuid().ToString("N"));
            var dbInexistente = Path.Combine(Path.GetTempPath(), "no_existe_" + Guid.NewGuid().ToString("N") + ".db");
            try
            {
                var svc = new BackupService(dbSourcePath: dbInexistente, backupsDir: dirDestino);
                var resultado = await svc.BackupNowAsync();

                resultado.Success.Should().BeFalse();
                resultado.Message.Should().Contain("base de datos");
            }
            finally
            {
                try { Directory.Delete(dirDestino, true); } catch { /* ignore */ }
            }
        }

        [Fact]
        public async Task ExportarBackupAAsync_exporta_db_e_instructivo_a_ruta_personalizada()
        {
            var dirFuente = Path.Combine(Path.GetTempPath(), "bm_exp_src_" + Guid.NewGuid().ToString("N"));
            var dirExport = Path.Combine(Path.GetTempPath(), "bm_exp_dst_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dirFuente);
            var dbFuente = Path.Combine(dirFuente, "BudgetManager.db");
            await File.WriteAllTextAsync(dbFuente, "sqlite-export-test");
            var archivoExportado = Path.Combine(dirExport, "MiBackupPendrive.db");

            try
            {
                var svc = new BackupService(dbSourcePath: dbFuente, backupsDir: dirFuente);
                var res = await svc.ExportarBackupAAsync(archivoExportado);

                res.Success.Should().BeTrue();
                File.Exists(archivoExportado).Should().BeTrue();
                (await File.ReadAllTextAsync(archivoExportado)).Should().Be("sqlite-export-test");
                File.Exists(Path.ChangeExtension(archivoExportado, ".txt")).Should().BeTrue();
            }
            finally
            {
                try { Directory.Delete(dirFuente, true); } catch { /* ignore */ }
                try { Directory.Delete(dirExport, true); } catch { /* ignore */ }
            }
        }

        [Fact]
        public async Task RestaurarBackupDesdeAsync_rechaza_archivo_invalido_y_restaura_db_sqlite_valida()
        {
            var dirTrabajo = Path.Combine(Path.GetTempPath(), "bm_rest_" + Guid.NewGuid().ToString("N"));
            var dirBackups = Path.Combine(Path.GetTempPath(), "bm_rest_bk_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dirTrabajo);
            Directory.CreateDirectory(dirBackups);

            var dbActiva = Path.Combine(dirTrabajo, "Activa.db");
            var dbBackupValido = Path.Combine(dirTrabajo, "BackupValido.db");
            var archivoCorrupto = Path.Combine(dirTrabajo, "Corrupto.db");

            try
            {
                // 1) Archivo no-SQLite -> debe rechazarse sin tocar la base activa
                await File.WriteAllTextAsync(archivoCorrupto, "esto no es una base sqlite");
                var svc = new BackupService(dbSourcePath: dbActiva, backupsDir: dirBackups);

                var fallo = await svc.RestaurarBackupDesdeAsync(archivoCorrupto);
                fallo.Success.Should().BeFalse("un archivo que no es SQLite válido debe ser rechazado");

                // 2) Crear una base activa con 1 cliente y un backup válido con 2 clientes
                var optActiva = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<BudgetManager.Models.Data.BudgetDbContext>()
                    .UseSqlite($"Data Source={dbActiva}").Options;
                using (var ctx = new BudgetManager.Models.Data.BudgetDbContext(optActiva))
                {
                    ctx.Database.EnsureCreated();
                    ctx.Clientes.Add(new BudgetManager.Models.Entities.Cliente { Nombre = "Cliente Viejo", Contacto = "1", Dni = "111", Activo = true });
                    await ctx.SaveChangesAsync();
                }

                var optBackup = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<BudgetManager.Models.Data.BudgetDbContext>()
                    .UseSqlite($"Data Source={dbBackupValido}").Options;
                using (var ctx = new BudgetManager.Models.Data.BudgetDbContext(optBackup))
                {
                    ctx.Database.EnsureCreated();
                    ctx.Clientes.Add(new BudgetManager.Models.Entities.Cliente { Nombre = "Paciente Restaurado 1", Contacto = "2", Dni = "222", Activo = true });
                    ctx.Clientes.Add(new BudgetManager.Models.Entities.Cliente { Nombre = "Paciente Restaurado 2", Contacto = "3", Dni = "333", Activo = true });
                    await ctx.SaveChangesAsync();
                }
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

                var ok = await svc.RestaurarBackupDesdeAsync(dbBackupValido);
                ok.Success.Should().BeTrue(ok.Message);

                // Debe haberse generado un backup preventivo en dirBackups
                Directory.GetFiles(dirBackups, "BudgetManager_*.db").Should().NotBeEmpty("antes de sobrescribir debe guardar un backup preventivo");

                // Y la base activa ahora debe tener los 2 pacientes del backup restaurado
                using (var ctx = new BudgetManager.Models.Data.BudgetDbContext(optActiva))
                {
                    var nombres = ctx.Clientes.Select(c => c.Nombre).ToList();
                    nombres.Should().HaveCount(2);
                    nombres.Should().Contain("Paciente Restaurado 1");
                }
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            }
            finally
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                try { Directory.Delete(dirTrabajo, true); } catch { /* ignore */ }
                try { Directory.Delete(dirBackups, true); } catch { /* ignore */ }
            }
        }
    }
}
