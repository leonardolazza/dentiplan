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

        public async Task<OperationResult<bool>> ExportarBackupAAsync(string rutaDestino)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rutaDestino))
                    return OperationResult<bool>.Fail("Debe indicar una ruta de destino válida para exportar el backup.");

                if (!File.Exists(_dbSourcePath))
                {
                    return OperationResult<bool>.Fail(
                        "No se encontró el archivo de base de datos para exportar.");
                }

                string fullTarget = Path.GetFullPath(rutaDestino);
                string? targetDir = Path.GetDirectoryName(fullTarget);
                if (!string.IsNullOrEmpty(targetDir))
                    Directory.CreateDirectory(targetDir);

                VolcarWalYCheckpoint();

                string temp = fullTarget + ".tmp";
                File.Copy(_dbSourcePath, temp, overwrite: true);
                if (File.Exists(fullTarget)) File.Delete(fullTarget);
                File.Move(temp, fullTarget);

                await EscribirInstructivoAsync(fullTarget);
                return OperationResult<bool>.Ok(true, $"Backup exportado con éxito en:\n{fullTarget}");
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al exportar el backup: {ex.Message}");
            }
        }

        public bool ValidarArchivoBackup(string rutaArchivo, out string motivoError)
        {
            motivoError = string.Empty;
            if (string.IsNullOrWhiteSpace(rutaArchivo) || !File.Exists(rutaArchivo))
            {
                motivoError = "El archivo seleccionado no existe.";
                return false;
            }

            try
            {
                var info = new FileInfo(rutaArchivo);
                if (info.Length < 100)
                {
                    motivoError = "El archivo seleccionado está vacío o no es una base de datos SQLite válida.";
                    return false;
                }

                // Verificar cabecera mágica de SQLite 3 ("SQLite format 3\0")
                byte[] header = new byte[16];
                using (var fs = new FileStream(rutaArchivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Read(header, 0, 16) < 16)
                    {
                        motivoError = "No se pudo leer el encabezado del archivo.";
                        return false;
                    }
                }
                string magic = System.Text.Encoding.ASCII.GetString(header, 0, 15);
                if (magic != "SQLite format 3")
                {
                    motivoError = "El archivo no tiene formato SQLite 3 válido.";
                    return false;
                }

                var cs = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                {
                    DataSource = rutaArchivo,
                    Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString();

                using var conn = new Microsoft.Data.Sqlite.SqliteConnection(cs);
                conn.Open();

                using (var cmdIntegrity = conn.CreateCommand())
                {
                    cmdIntegrity.CommandText = "PRAGMA integrity_check;";
                    var res = cmdIntegrity.ExecuteScalar()?.ToString();
                    if (!string.Equals(res, "ok", StringComparison.OrdinalIgnoreCase))
                    {
                        motivoError = $"La verificación de integridad de SQLite falló: {res}";
                        return false;
                    }
                }

                using (var cmdTablas = conn.CreateCommand())
                {
                    cmdTablas.CommandText =
                        "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Clientes','Presupuestos','Pagos');";
                    int count = Convert.ToInt32(cmdTablas.ExecuteScalar());
                    if (count < 3)
                    {
                        motivoError = "El archivo SQLite no contiene las tablas de DentiPlan (Clientes, Presupuestos, Pagos).";
                        return false;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                motivoError = $"El archivo no es una base de datos SQLite válida: {ex.Message}";
                return false;
            }
        }

        public async Task<OperationResult<bool>> RestaurarBackupDesdeAsync(string rutaOrigen)
        {
            try
            {
                if (!ValidarArchivoBackup(rutaOrigen, out string motivo))
                    return OperationResult<bool>.Fail(motivo);

                string fullOrigen = Path.GetFullPath(rutaOrigen);
                string fullDestino = Path.GetFullPath(_dbSourcePath);
                if (string.Equals(fullOrigen, fullDestino, StringComparison.OrdinalIgnoreCase))
                    return OperationResult<bool>.Fail("El archivo seleccionado ya es la base de datos activa.");

                // 1) Si ya existe una base activa, hacer un backup preventivo antes de sobrescribir.
                if (File.Exists(fullDestino))
                {
                    await BackupNowAsync();
                }

                // 2) Volcar y liberar pools de conexiones SQLite sobre la base activa para poder reemplazarla.
                VolcarWalYCheckpoint();
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

                string? dirDestino = Path.GetDirectoryName(fullDestino);
                if (!string.IsNullOrEmpty(dirDestino))
                    Directory.CreateDirectory(dirDestino);

                // 3) Copia atómica y limpieza de archivos -wal / -shm viejos para que no corrompan el archivo restaurado.
                string temp = fullDestino + ".restore.tmp";
                File.Copy(fullOrigen, temp, overwrite: true);

                string walPath = fullDestino + "-wal";
                string shmPath = fullDestino + "-shm";
                if (File.Exists(walPath)) { try { File.Delete(walPath); } catch { } }
                if (File.Exists(shmPath)) { try { File.Delete(shmPath); } catch { } }

                File.Copy(temp, fullDestino, overwrite: true);
                try { File.Delete(temp); } catch { }

                // 4) Aplicar migraciones pendientes si el backup era de una versión anterior (ej. sin columna modalidad en Pagos).
                try
                {
                    var options = new DbContextOptionsBuilder<BudgetDbContext>()
                        .UseSqlite($"Data Source={fullDestino}")
                        .Options;
                    using var ctx = new BudgetDbContext(options);
                    await ctx.Database.MigrateAsync();
                }
                catch
                {
                    // Si la BD fue creada con EnsureCreated en tests, MigrateAsync puede no aplicar; la copia ya quedó lista.
                }

                return OperationResult<bool>.Ok(true, "Base de datos restaurada con éxito. Los datos ya están disponibles.");
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al restaurar el backup: {ex.Message}");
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
