using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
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

        /// <summary>
        /// Días hacia atrás en los que, además de las copias más recientes, se conserva una copia
        /// por día (la última de ese día). Con backups cada pocas horas, las 20 más recientes
        /// cubren solo 3 o 4 días; esto garantiza poder volver a cualquier día del último mes.
        /// </summary>
        public const int DiasHistoricoPorDefecto = 30;

        /// <summary>
        /// Cada cuánto se hace el backup automático mientras la app está abierta. Si pasó este
        /// tiempo desde el último backup (de cualquier tipo), se genera uno nuevo.
        /// </summary>
        public static readonly TimeSpan IntervaloAutomatico = TimeSpan.FromHours(4);

        private readonly string _dbSourcePath;
        private readonly string _backupsDir;
        private readonly int _maxBackups;
        private readonly int _diasHistorico;

        /// <summary>
        /// Evita dos backups a la vez (por ejemplo, el automático justo cuando el usuario cierra
        /// la app o pide uno manual): ambos escribirían el mismo archivo del mismo minuto.
        /// </summary>
        private readonly SemaphoreSlim _unBackupALaVez = new(1, 1);

        /// <summary>
        /// Constructor por defecto: usa la base de datos real de la app (AppPaths.DatabasePath)
        /// y la carpeta Backups/. Los parametros opcionales permiten inyectar rutas en tests.
        /// </summary>
        /// <param name="maxBackups">
        /// Copias .db a conservar; las mas antiguas se purgan tras cada backup. Un valor &lt;= 0
        /// desactiva la purga (conserva todo).
        /// </param>
        /// <param name="diasHistorico">
        /// Días con una copia diaria garantizada además de las <paramref name="maxBackups"/> más
        /// recientes. 0 (por defecto) mantiene solo la regla de las N más recientes.
        /// </param>
        public BackupService(string? dbSourcePath = null, string? backupsDir = null, int maxBackups = MaxBackupsPorDefecto, int diasHistorico = 0)
        {
            _dbSourcePath = dbSourcePath ?? AppPaths.DatabasePath;
            _backupsDir = backupsDir ?? AppPaths.BackupsDir;
            _maxBackups = maxBackups;
            _diasHistorico = diasHistorico;
        }

        /// <summary>
        /// Fecha del backup más reciente de la carpeta (manual, automático o al cerrar), o null
        /// si todavía no hay ninguno.
        /// </summary>
        public DateTime? ObtenerFechaUltimoBackup()
        {
            try
            {
                if (!Directory.Exists(_backupsDir)) return null;
                var ultimo = new DirectoryInfo(_backupsDir)
                    .GetFiles("BudgetManager_*.db")
                    .OrderByDescending(f => f.LastWriteTime)
                    .FirstOrDefault();
                return ultimo?.LastWriteTime;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Regla del backup automático: hace falta si nunca hubo uno o si el último tiene más
        /// de <paramref name="intervalo"/>. Pura, para testearla sin archivos.
        /// </summary>
        public static bool CorrespondeBackupAutomatico(DateTime? ultimoBackup, DateTime ahora, TimeSpan intervalo)
            => ultimoBackup == null || ahora - ultimoBackup.Value >= intervalo;

        /// <summary>
        /// Genera un backup solo si corresponde según <see cref="CorrespondeBackupAutomatico"/>.
        /// Devuelve Ok(true) si lo generó, Ok(false) si no hacía falta, o Fail si falló.
        /// </summary>
        public async Task<OperationResult<bool>> BackupAutomaticoSiCorrespondeAsync(TimeSpan intervalo)
        {
            if (!CorrespondeBackupAutomatico(ObtenerFechaUltimoBackup(), DateTime.Now, intervalo))
                return OperationResult<bool>.Ok(false, "El último backup es reciente; no hace falta otro.");

            return await BackupNowAsync();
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
            await _unBackupALaVez.WaitAsync();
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
            finally
            {
                _unBackupALaVez.Release();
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
                var archivos = new DirectoryInfo(_backupsDir).GetFiles("BudgetManager_*.db");
                var aBorrar = SeleccionarBackupsAPurgar(
                    archivos.Select(f => (f.FullName, f.LastWriteTime)),
                    _maxBackups, _diasHistorico, DateTime.Now);
                var copias = archivos.Where(f => aBorrar.Contains(f.FullName)).ToList();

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
        /// Decide qué copias borrar. Se conservan: las <paramref name="maxBackups"/> más recientes
        /// y, si <paramref name="diasHistorico"/> &gt; 0, la última copia de cada día de los últimos
        /// <paramref name="diasHistorico"/> días. Todo lo demás se purga. Pura, para testearla.
        /// </summary>
        public static HashSet<string> SeleccionarBackupsAPurgar(
            IEnumerable<(string ruta, DateTime fecha)> copias, int maxBackups, int diasHistorico, DateTime ahora)
        {
            var ordenadas = copias.OrderByDescending(c => c.fecha).ToList();
            var conservar = new HashSet<string>(ordenadas.Take(maxBackups).Select(c => c.ruta));

            if (diasHistorico > 0)
            {
                var desde = ahora.Date.AddDays(-(diasHistorico - 1));
                foreach (var delDia in ordenadas.Where(c => c.fecha >= desde).GroupBy(c => c.fecha.Date))
                    conservar.Add(delDia.First().ruta); // ya están ordenadas: First() es la última del día
            }

            return new HashSet<string>(ordenadas.Select(c => c.ruta).Where(r => !conservar.Contains(r)));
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
