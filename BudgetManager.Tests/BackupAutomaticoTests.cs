using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Helpers;
using BudgetManager.Services.Implementations;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Backup automático: al abrir y cada 4 horas si el último es viejo, historial de una copia
    /// por día durante 30 días, y el texto del indicador "Último backup".
    /// </summary>
    public class BackupAutomaticoTests
    {
        private static readonly TimeSpan Cuatro = TimeSpan.FromHours(4);
        private static readonly DateTime Ahora = new(2026, 12, 8, 15, 0, 0);

        private static string NuevoDir(string prefijo)
        {
            var d = Path.Combine(Path.GetTempPath(), prefijo + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        // ---------- Cuándo corresponde ----------

        [Fact]
        public void Corresponde_si_nunca_hubo_backup()
            => BackupService.CorrespondeBackupAutomatico(null, Ahora, Cuatro).Should().BeTrue();

        [Fact]
        public void No_corresponde_si_el_ultimo_es_reciente()
            => BackupService.CorrespondeBackupAutomatico(Ahora.AddHours(-1), Ahora, Cuatro).Should().BeFalse();

        [Fact]
        public void Corresponde_si_pasaron_4_horas_o_mas()
        {
            BackupService.CorrespondeBackupAutomatico(Ahora.AddHours(-4), Ahora, Cuatro).Should().BeTrue();
            BackupService.CorrespondeBackupAutomatico(Ahora.AddDays(-2), Ahora, Cuatro).Should().BeTrue();
        }

        [Fact]
        public async Task BackupAutomatico_no_duplica_si_hay_uno_reciente_y_genera_si_no_hay()
        {
            var dirFuente = NuevoDir("bm_auto_src_");
            var dirDestino = NuevoDir("bm_auto_dst_");
            var db = Path.Combine(dirFuente, "BudgetManager.db");
            await File.WriteAllTextAsync(db, "db");
            try
            {
                var svc = new BackupService(dbSourcePath: db, backupsDir: dirDestino);
                svc.ObtenerFechaUltimoBackup().Should().BeNull();

                var primero = await svc.BackupAutomaticoSiCorrespondeAsync(Cuatro);
                primero.Success.Should().BeTrue();
                primero.Data.Should().BeTrue("no había ningún backup");
                svc.ObtenerFechaUltimoBackup().Should().NotBeNull();

                var segundo = await svc.BackupAutomaticoSiCorrespondeAsync(Cuatro);
                segundo.Success.Should().BeTrue();
                segundo.Data.Should().BeFalse("el backup recién hecho tiene menos de 4 horas");
                Directory.GetFiles(dirDestino, "BudgetManager_*.db").Should().HaveCount(1);
            }
            finally
            {
                try { Directory.Delete(dirFuente, true); } catch { }
                try { Directory.Delete(dirDestino, true); } catch { }
            }
        }

        [Fact]
        public async Task Dos_backups_a_la_vez_no_se_pisan()
        {
            var dirFuente = NuevoDir("bm_conc_src_");
            var dirDestino = NuevoDir("bm_conc_dst_");
            var db = Path.Combine(dirFuente, "BudgetManager.db");
            await File.WriteAllTextAsync(db, "db");
            try
            {
                var svc = new BackupService(dbSourcePath: db, backupsDir: dirDestino);
                var resultados = await Task.WhenAll(svc.BackupNowAsync(), svc.BackupNowAsync());
                resultados.Should().OnlyContain(r => r.Success);
            }
            finally
            {
                try { Directory.Delete(dirFuente, true); } catch { }
                try { Directory.Delete(dirDestino, true); } catch { }
            }
        }

        // ---------- Retención: 20 recientes + una por día durante 30 días ----------

        [Fact]
        public void Retencion_sin_historico_conserva_solo_las_N_mas_recientes()
        {
            var copias = Enumerable.Range(0, 5).Select(i => ($"b{i}", Ahora.AddHours(-i))).ToList();
            var borrar = BackupService.SeleccionarBackupsAPurgar(copias, 2, 0, Ahora);
            borrar.Should().BeEquivalentTo(new[] { "b2", "b3", "b4" });
        }

        [Fact]
        public void Retencion_conserva_la_ultima_copia_de_cada_dia_del_historico()
        {
            // 3 copias por día (9, 13 y 17 h) durante 10 días: 30 copias.
            var copias = (from dia in Enumerable.Range(0, 10)
                          from hora in new[] { 9, 13, 17 }
                          let fecha = Ahora.Date.AddDays(-dia).AddHours(hora)
                          select ($"d{dia}_{hora}", fecha)).ToList();

            var borrar = BackupService.SeleccionarBackupsAPurgar(copias, 3, 30, Ahora);
            var conservadas = copias.Select(c => c.Item1).Where(r => !borrar.Contains(r)).ToList();

            for (int dia = 0; dia < 10; dia++)
                conservadas.Should().Contain($"d{dia}_17", $"la última copia del día -{dia} se conserva");
            conservadas.Should().Contain("d0_13").And.Contain("d0_9", "las 3 más recientes también se conservan");
            borrar.Should().Contain("d5_9", "una copia intermedia de un día viejo se purga");
        }

        [Fact]
        public void Retencion_purga_los_dias_fuera_del_historico()
        {
            var copias = new[]
            {
                ("hoy", Ahora),
                ("hace40dias", Ahora.AddDays(-40)),
            };
            var borrar = BackupService.SeleccionarBackupsAPurgar(copias, 1, 30, Ahora);
            borrar.Should().BeEquivalentTo(new[] { "hace40dias" });
        }

        // ---------- Indicador ----------

        [Fact]
        public void Indicador_muestra_nunca_hoy_ayer_o_fecha()
        {
            UiHelpers.TextoUltimoBackup(null, Ahora).Should().Be("nunca");
            UiHelpers.TextoUltimoBackup(new DateTime(2026, 12, 8, 14, 30, 0), Ahora).Should().Be("hoy 14:30");
            UiHelpers.TextoUltimoBackup(new DateTime(2026, 12, 7, 18, 2, 0), Ahora).Should().Be("ayer 18:02");
            UiHelpers.TextoUltimoBackup(new DateTime(2026, 12, 5, 9, 15, 0), Ahora).Should().Be("05/12/2026 09:15");
        }
    }
}
