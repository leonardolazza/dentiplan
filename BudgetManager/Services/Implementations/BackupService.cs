using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Services.Interfaces;

namespace BudgetManager.Services.Implementations
{
    /// <summary>
    /// Backup de la base de datos SQL Server Express invocando sqlcmd con BACKUP DATABASE.
    /// El volcado se guarda en la carpeta Backups/ junto al ejecutable, con timestamp.
    /// No depende de SMO ni de ensamblados externos: usa el sqlcmd.exe del sistema.
    /// </summary>
    public class BackupService : IBackupService
    {
        private const string FallbackServer = @".\SQLEXPRESS";
        private const string FallbackDatabase = "BudgetManagerDb";

        public (string Server, string Database, string BakPath) BuildBackupTarget()
        {
            var cs = DatabaseConfig.ConnectionString;
            var server = Extraer(cs, "Server=") ?? FallbackServer;
            var database = Extraer(cs, "Database=") ?? FallbackDatabase;

            var dir = Path.Combine(AppContext.BaseDirectory, "Backups");
            Directory.CreateDirectory(dir);
            var bak = Path.Combine(dir, $"{database}_{DateTime.Now:yyyyMMdd_HHmm}.bak");
            return (server, database, bak);
        }

        public async Task<OperationResult<bool>> BackupNowAsync()
        {
            try
            {
                var (server, database, bakPath) = BuildBackupTarget();
                var safeBak = bakPath.Replace("'", "''");
                var sql = $"BACKUP DATABASE [{database}] TO DISK='{safeBak}' WITH INIT, STATS=10";

                var psi = new ProcessStartInfo
                {
                    FileName = "sqlcmd.exe",
                    Arguments = $"-S \"{server}\" -C -Q \"{sql}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                    return OperationResult<bool>.Fail("No se pudo iniciar el proceso sqlcmd.");

                var error = await proc.StandardError.ReadToEndAsync();
                await proc.WaitForExitAsync();

                if (proc.ExitCode == 0)
                    return OperationResult<bool>.Ok(true, $"Backup generado en: {bakPath}");
                return OperationResult<bool>.Fail($"sqlcmd falló (código {proc.ExitCode}): {error}");
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al generar el backup: {ex.Message}");
            }
        }

        private static string? Extraer(string cs, string key)
        {
            if (string.IsNullOrWhiteSpace(cs)) return null;
            var idx = cs.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            var start = idx + key.Length;
            var end = cs.IndexOf(';', start);
            var value = end < 0 ? cs.Substring(start) : cs.Substring(start, end - start);
            return value.Trim().Trim('"', '\'');
        }
    }
}
