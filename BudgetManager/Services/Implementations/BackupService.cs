using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Services.Implementations
{
    /// <summary>
    /// Backup de la base de datos SQL Server Express invocando sqlcmd con BACKUP DATABASE.
    /// El volcado se guarda en la carpeta Backups/ junto al ejecutable, con timestamp.
    /// Ademas genera un instructivo (.txt) por cada backup con la fecha de generacion y el
    /// rango de datos resguardados (fechas de los pagos registrados).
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
                // 1) Verificar que SQL Server responde antes de intentar el volcado.
                using (var ctx = new BudgetDbContext())
                {
                    if (!await ctx.Database.CanConnectAsync())
                    {
                        return OperationResult<bool>.Fail(
                            "No se pudo conectar con SQL Server. Verifique que el servicio " +
                            "SQL Server Express esté iniciado y que la base de datos exista.");
                    }
                }

                // 2) Verificar que sqlcmd.exe esté disponible en el sistema.
                if (!SqlcmdDisponible())
                {
                    return OperationResult<bool>.Fail(
                        "No se encontró 'sqlcmd.exe' en el sistema. Instale las herramientas de " +
                        "línea de comandos de SQL Server (sqlcmd) para poder generar el backup.");
                }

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
                {
                    await EscribirInstructivoAsync(bakPath, server, database);
                    return OperationResult<bool>.Ok(true, $"Backup generado en: {bakPath}");
                }
                return OperationResult<bool>.Fail($"sqlcmd falló (código {proc.ExitCode}): {error}");
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al generar el backup: {ex.Message}");
            }
        }

        /// <summary>
        /// Escribe un instructivo (.txt) junto al .bak con la fecha de generacion y el rango
        /// de datos resguardados (fechas minima y maxima de los pagos registrados).
        /// Tambien asegura un LEEME.txt general en la carpeta Backups.
        /// </summary>
        private async Task EscribirInstructivoAsync(string bakPath, string server, string database)
        {
            try
            {
                var dir = Path.GetDirectoryName(bakPath) ?? AppContext.BaseDirectory;
                var nombreBak = Path.GetFileName(bakPath);
                var txtPath = Path.Combine(dir, Path.GetFileNameWithoutExtension(bakPath) + ".txt");

                var (min, max) = await ObtenerRangoDatosAsync();
                var rango = (min.HasValue && max.HasValue)
                    ? $"{min.Value:dd/MM/yyyy} hasta {max.Value:dd/MM/yyyy}"
                    : "aún no hay pagos registrados (la base de datos no contiene movimientos)";

                var lineas = new[]
                {
                    "ARCHIVO DE BACKUP GENERADO",
                    "===========================",
                    "",
                    $"Fecha y hora de generación : {DateTime.Now:dd/MM/yyyy HH:mm:ss}",
                    $"Base de datos              : {database}",
                    $"Servidor                   : {server}",
                    $"Archivo .bak               : {nombreBak}",
                    "",
                    "RANGO DE DATOS RESGUARDADOS",
                    "---------------------------",
                    $"Registros guardados desde  : {rango}",
                    "(corresponde al rango de fechas de los pagos/ingresos registrados en la base de datos)",
                    "",
                    "INSTRUCCIONES DE RESTAURACION",
                    "----------------------------",
                    "1. Abrir SQL Server Management Studio (SSMS) o usar sqlcmd.",
                    "2. Restaurar la base de datos desde el archivo .bak correspondiente. Ejemplo (sqlcmd):",
                    $"      sqlcmd -S \"{server}\" -C -Q \"RESTORE DATABASE [{database}] FROM DISK='<ruta>\\{nombreBak}' WITH REPLACE\"",
                    "3. Este backup es un volcado COMPLETO de la base de datos al momento de la generación.",
                };

                await File.WriteAllLinesAsync(txtPath, lineas);

                var leeme = Path.Combine(dir, "LEEME.txt");
                if (!File.Exists(leeme))
                {
                    var general = new[]
                    {
                        "CARPETA DE BACKUPS - GESTOR DE PRESUPUESTOS",
                        "===========================================",
                        "",
                        "Cada archivo .bak es un respaldo COMPLETO de la base de datos, generado con",
                        "sqlcmd (BACKUP DATABASE). Junto a cada .bak hay un archivo .txt con el",
                        "instructivo: fecha de generación y rango de datos resguardados.",
                        "",
                        "Para restaurar, usar el archivo .bak con la fecha deseada (ver su .txt).",
                    };
                    await File.WriteAllLinesAsync(leeme, general);
                }
            }
            catch
            {
                // El instructivo es accesorio: si falla, no debe invalidar el backup ya realizado.
            }
        }

        /// <summary>
        /// Rango de fechas de los pagos registrados (Activo). Devuelve null si no hay pagos.
        /// </summary>
        private async Task<(DateTime? min, DateTime? max)> ObtenerRangoDatosAsync()
        {
            try
            {
                using var ctx = new BudgetDbContext();
                var consulta = ctx.Pagos.Where(p => p.Activo);
                var min = await consulta.MinAsync(p => (DateTime?)p.FechaPago);
                var max = await consulta.MaxAsync(p => (DateTime?)p.FechaPago);
                return (min, max);
            }
            catch
            {
                return (null, null);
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

        /// <summary>
        /// Indica si sqlcmd.exe esta disponible en el PATH del sistema. No lanza: cualquier
        /// fallo se trata como "no disponible".
        /// </summary>
        private static bool SqlcmdDisponible()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c where sqlcmd.exe",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc == null) return false;
                var salida = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit();
                return proc.ExitCode == 0 && !string.IsNullOrWhiteSpace(salida);
            }
            catch
            {
                return false;
            }
        }
    }
}
