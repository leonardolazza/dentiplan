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
    /// M-01: el backup corre en CADA cierre de la app y nunca borraba los .db viejos, con lo
    /// cual la carpeta Backups/ del cliente crecia sin limite (cada copia pesa lo que la DB).
    /// Ahora se conservan las N copias mas recientes y se purgan las anteriores junto con su
    /// instructivo .txt. El LEEME.txt general nunca se toca.
    /// </summary>
    public class BackupRetencionTests
    {
        private static string NuevoDir(string prefijo)
        {
            var d = Path.Combine(Path.GetTempPath(), prefijo + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        [Fact]
        public async Task BackupNowAsync_conserva_solo_las_N_copias_mas_recientes()
        {
            var dirFuente = NuevoDir("bm_ret_src_");
            var dirDestino = NuevoDir("bm_ret_dst_");
            var dbFuente = Path.Combine(dirFuente, "BudgetManager.db");
            await File.WriteAllTextAsync(dbFuente, "db");

            try
            {
                // 7 backups viejos ya existentes, con fechas de escritura crecientes.
                var baseTime = DateTime.Now.AddDays(-10);
                for (int i = 0; i < 7; i++)
                {
                    var viejo = Path.Combine(dirDestino, $"BudgetManager_2026010{i}_1200.db");
                    await File.WriteAllTextAsync(viejo, "viejo" + i);
                    File.SetLastWriteTime(viejo, baseTime.AddHours(i));
                    var txt = Path.ChangeExtension(viejo, ".txt");
                    await File.WriteAllTextAsync(txt, "instructivo" + i);
                    File.SetLastWriteTime(txt, baseTime.AddHours(i));
                }

                var svc = new BackupService(dbSourcePath: dbFuente, backupsDir: dirDestino, maxBackups: 3);
                var res = await svc.BackupNowAsync();
                res.Success.Should().BeTrue();

                var copias = Directory.GetFiles(dirDestino, "BudgetManager_*.db");
                copias.Should().HaveCount(3, "debe conservar exactamente maxBackups copias");

                // La copia recien creada (la mas nueva) tiene que sobrevivir.
                var masNueva = copias.OrderByDescending(f => File.GetLastWriteTime(f)).First();
                (await File.ReadAllTextAsync(masNueva)).Should().Be("db");

                // Los .txt de los backups purgados tambien se van.
                var textos = Directory.GetFiles(dirDestino, "BudgetManager_*.txt");
                textos.Should().HaveCount(3, "cada .db conservado mantiene su instructivo");
            }
            finally
            {
                try { Directory.Delete(dirFuente, true); } catch { }
                try { Directory.Delete(dirDestino, true); } catch { }
            }
        }

        [Fact]
        public async Task BackupNowAsync_no_borra_el_LEEME_general()
        {
            var dirFuente = NuevoDir("bm_ret2_src_");
            var dirDestino = NuevoDir("bm_ret2_dst_");
            var dbFuente = Path.Combine(dirFuente, "BudgetManager.db");
            await File.WriteAllTextAsync(dbFuente, "db");

            try
            {
                var leeme = Path.Combine(dirDestino, "LEEME.txt");
                await File.WriteAllTextAsync(leeme, "no me borres");

                for (int i = 0; i < 5; i++)
                {
                    var viejo = Path.Combine(dirDestino, $"BudgetManager_2026020{i}_1200.db");
                    await File.WriteAllTextAsync(viejo, "viejo" + i);
                    File.SetLastWriteTime(viejo, DateTime.Now.AddDays(-5).AddHours(i));
                }

                var svc = new BackupService(dbSourcePath: dbFuente, backupsDir: dirDestino, maxBackups: 2);
                await svc.BackupNowAsync();

                File.Exists(leeme).Should().BeTrue("el LEEME general no es un backup");
                (await File.ReadAllTextAsync(leeme)).Should().Be("no me borres");
                Directory.GetFiles(dirDestino, "BudgetManager_*.db").Should().HaveCount(2);
            }
            finally
            {
                try { Directory.Delete(dirFuente, true); } catch { }
                try { Directory.Delete(dirDestino, true); } catch { }
            }
        }

        [Fact]
        public async Task BackupNowAsync_con_menos_copias_que_el_limite_no_borra_nada()
        {
            var dirFuente = NuevoDir("bm_ret3_src_");
            var dirDestino = NuevoDir("bm_ret3_dst_");
            var dbFuente = Path.Combine(dirFuente, "BudgetManager.db");
            await File.WriteAllTextAsync(dbFuente, "db");

            try
            {
                var viejo = Path.Combine(dirDestino, "BudgetManager_20260301_1200.db");
                await File.WriteAllTextAsync(viejo, "unico-viejo");
                File.SetLastWriteTime(viejo, DateTime.Now.AddDays(-1));

                var svc = new BackupService(dbSourcePath: dbFuente, backupsDir: dirDestino, maxBackups: 10);
                await svc.BackupNowAsync();

                Directory.GetFiles(dirDestino, "BudgetManager_*.db").Should().HaveCount(2);
                File.Exists(viejo).Should().BeTrue("por debajo del limite no se purga nada");
            }
            finally
            {
                try { Directory.Delete(dirFuente, true); } catch { }
                try { Directory.Delete(dirDestino, true); } catch { }
            }
        }
    }
}
