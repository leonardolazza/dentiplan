using System;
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
    /// Backup de la base de datos SQLite embebida copiando el archivo .db a la carpeta
    /// Backups/ (junto al ejecutable) con timestamp, e generando un instructivo .txt con la
    /// fecha de generacion y el rango de datos resguardados (fechas de los pagos registrados).
    /// Como SQLite es un unico archivo, el respaldo es una copia del .db; restaurar es copiar
    /// el .db de vuelta a la ubicacion de la base de datos. No requiere procesos externos.
    /// </summary>
    public class BackupService : IBackupService
    {
        /// <summary>
        /// Cantidad de backups (.db) que se conservan en la carpeta Backups/. El backup corre
        /// en cada cierre de la app, asi que sin un limite la carpeta del cliente crece sin
        /// fin (M-01). Con 20 se cubre mas de un mes de uso diario intenso.
        /// </summary>
        public const int MaxBackupsPorDefecto = 20;

        private readonly string _dbSourcePath;
        private readonly string _backupsDir;
        private readonly int _maxBackups;

        /// <summary>
        /// Constructor por defecto: usa la base de datos real de la app (AppPaths.DatabasePath)
        /// y la carpeta Backups/. Los parametros opcionales permiten inyectar rutas en tests.
        /// </summary>
        /// <param name="maxBackups">
        /// Copias .db a conservar; las mas antiguas se purgan tras cada backup. Un valor &lt;= 0
        /// desactiva la purga (conserva todo).
        /// </param>
        public BackupService(string? dbSourcePath = null, string? backupsDir = null, int maxBackups = MaxBackupsPorDefecto)
        {
            _dbSourcePath = dbSourcePath ?? AppPaths.DatabasePath;
            _backupsDir = backupsDir ?? AppPaths.BackupsDir;
            _maxBackups = maxBackups;
        }

        /// <summary>
        /// Ruta destino del backup: carpeta Backups/ con nombre "BudgetManager_aaaammdd_HHmm.db".
        /// </summary>
        public string BuildBackupTarget()
        {
            Directory.CreateDirectory(_backupsDir);
            return Path.Combine(_backupsDir, $"BudgetManager_{DateTime.Now:yyyyMMdd_HHmm}.db");
        }

        public async Task<OperationResult<bool>> BackupNowAsync()
        {
            try
            {
                if (!File.Exists(_dbSourcePath))
                {
                    return OperationResult<bool>.Fail(
                        "No se encontró el archivo de base de datos. Es posible que aún no se " +
                        "haya creado (abra la aplicación al menos una vez).");
                }

                var destino = BuildBackupTarget();

                // SQLite puede tener transacciones confirmadas aún en el WAL (-wal / -shm) que
                // el File.Copy crudo omitiría. Volcamos el WAL al archivo principal (TRUNCATE) y
                // copiamos a un nombre temporal para luego renombrar de forma atómica: si el
                // rename falla, nunca queda un .db truncado a medias.
                VolcarWalYCheckpoint();

                string temp = destino + ".tmp";
                File.Copy(_dbSourcePath, temp, overwrite: true);
                if (File.Exists(destino)) File.Delete(destino);
                File.Move(temp, destino);

                await EscribirInstructivoAsync(destino);
                PurgarBackupsAntiguos();
                return OperationResult<bool>.Ok(true, $"Backup generado en: {destino}");
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al generar el backup: {ex.Message}");
            }
        }

        /// <summary>
        /// Fuerza el volcado del WAL al archivo de base de datos principal para que un
        /// File.Copy posterior incluya las transacciones confirmadas. No lanza: si no se
        /// puede abrir la conexión (p.ej. otro proceso la tiene exclusiva), el backup
        /// igual copia el .db tal cual; el caller decide si eso es aceptable.
        /// </summary>
        private void VolcarWalYCheckpoint()
        {
            try
            {
                // Microsoft.Data.Sqlite comparte el mismo motor que EF; abrir la conexión
                // y pedir checkpoint TRUNCATE vuelca los -wal al .db y los trunca.
                using var conn = new Microsoft.Data.Sqlite.SqliteConnection(
                    $"Data Source={_dbSourcePath}");
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // El backup prosigue con el .db actual; el WAL podría no estar incluido.
            }
        }

        /// <summary>
        /// Conserva las <see cref="_maxBackups"/> copias .db mas recientes de la carpeta
        /// Backups/ y borra las anteriores junto con su instructivo .txt homonimo. Solo mira
        /// archivos con el prefijo "BudgetManager_", de modo que el LEEME.txt general y
        /// cualquier archivo ajeno quedan intactos. No lanza: la purga es housekeeping y no
        /// debe invalidar un backup que ya se escribio correctamente.
        /// </summary>
        private void PurgarBackupsAntiguos()
        {
            if (_maxBackups <= 0) return;

            try
            {
                var copias = new DirectoryInfo(_backupsDir)
                    .GetFiles("BudgetManager_*.db")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Skip(_maxBackups)
                    .ToList();

                foreach (var copia in copias)
                {
                    try
                    {
                        var instructivo = Path.ChangeExtension(copia.FullName, ".txt");
                        if (File.Exists(instructivo)) File.Delete(instructivo);
                        copia.Delete();
                    }
                    catch
                    {
                        // Un archivo bloqueado (antivirus, explorador abierto) no debe cortar
                        // la purga del resto.
                    }
                }
            }
            catch
            {
                // Carpeta inaccesible: el backup ya quedo hecho, no se degrada por la limpieza.
            }
        }

        /// <summary>
        /// Escribe un instructivo (.txt) junto al .db con la fecha de generacion y el rango
        /// de datos resguardados (fechas minima y maxima de los pagos registrados).
        /// Tambien asegura un LEEME.txt general en la carpeta Backups.
        /// </summary>
        private async Task EscribirInstructivoAsync(string dbPath)
        {
            try
            {
                var dir = Path.GetDirectoryName(dbPath) ?? AppContext.BaseDirectory;
                var nombreDb = Path.GetFileName(dbPath);
                var txtPath = Path.Combine(dir, Path.GetFileNameWithoutExtension(dbPath) + ".txt");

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
                    $"Archivo de base de datos    : {nombreDb}",
                    "",
                    "RANGO DE DATOS RESGUARDADOS",
                    "---------------------------",
                    $"Registros guardados desde  : {rango}",
                    "(corresponde al rango de fechas de los pagos/ingresos registrados en la base de datos)",
                    "",
                    "INSTRUCCIONES DE RESTAURACION",
                    "----------------------------",
                    "1. Cerrar la aplicación DentiPlan.",
                    "2. Copiar este archivo .db reemplazando la base de datos actual en:",
                    $"      {AppPaths.DatabasePath}",
                    "3. Este backup es una COPIA COMPLETA del archivo de base de datos SQLite.",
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
                        "Cada archivo .db es un respaldo COMPLETO de la base de datos SQLite,",
                        "generado copiando el archivo de base de datos de la aplicación.",
                        "Junto a cada .db hay un archivo .txt con el instructivo: fecha de",
                        "generación y rango de datos resguardados.",
                        "",
                        "Para restaurar, copie el .db deseado sobre la base de datos actual.",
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
    }
}
