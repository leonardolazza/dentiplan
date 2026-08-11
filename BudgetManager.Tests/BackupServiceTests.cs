using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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
    }
}
