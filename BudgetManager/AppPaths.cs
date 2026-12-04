using System;
using System.IO;

namespace BudgetManager
{
    /// <summary>
    /// Rutas de la aplicacion resueltas de forma relativa al directorio del ensamblado
    /// (AppContext.BaseDirectory), de modo que la aplicacion sea portable y no dependa
    /// de rutas absolutas ni de la estructura de carpetas del proyecto en desarrollo.
    /// Todas las carpetas y archivos se calculan a partir de BaseDir.
    /// </summary>
    public static class AppPaths
    {
        /// <summary>Directorio del ejecutable (donde reside el .exe / ensamblado).</summary>
        public static string BaseDir => AppContext.BaseDirectory;

        // ID-026: los backups y los logs viven en el perfil del usuario (%LocalAppData%\DentiPlan),
        // NO junto al ejecutable. En una instalación típica el .exe queda en C:\Program Files, donde
        // el usuario común NO tiene permiso de escritura: dejar estas carpetas en BaseDir hacía que
        // los backups y los logs fallaran en silencio en la PC del cliente. Esto es consistente con
        // la DB y los aranceles (que ya viven en el perfil) y garantiza que TODO lo persistente sea
        // escribible sin importar dónde se instale la app.
        public static string BackupsDir => Path.Combine(DatabaseDir, "Backups");
        public static string LogsDir => Path.Combine(DatabaseDir, "logs");
        public static string ErrorLogPath => Path.Combine(LogsDir, "error.log");

        public static string ArancelesJson => Path.Combine(BaseDir, "aranceles.json");
        /// <summary>
        /// Ruta de respaldo de aranceles.json en el perfil del usuario (%LocalAppData%\DentiPlan).
        /// Se usa cuando la ruta junto al ejecutable no es escribible (p.ej. la app instalada en
        /// C:\Program Files, donde el usuario común no tiene permiso de escritura). Siempre es
        /// escribible, por lo que garantiza que los aranceles editados se persistan.
        /// </summary>
        public static string ArancelesJsonUsuario => Path.Combine(DatabaseDir, "aranceles.json");
        /// <summary>
        /// Ruta del archivo JSON con los datos configurables del consultorio (nombre, matrícula,
        /// dirección, teléfono, email, logo opcional) que se imprimen en los encabezados de los PDF.
        /// </summary>
        public static string ConsultorioJsonPath => Path.Combine(DatabaseDir, "consultorio.json");
        public static string AppSettingsPath => Path.Combine(BaseDir, "appsettings.json");

        /// <summary>
        /// Directorio de la base de datos SQLite embebida en el perfil del usuario
        /// (%LocalAppData%\DentiPlan). Se crea en runtime; la DB no se entrega vacía.
        /// </summary>
        public static string DatabaseDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DentiPlan");

        /// <summary>Ruta del archivo de base de datos SQLite (BudgetManager.db).</summary>
        public static string DatabasePath => Path.Combine(DatabaseDir, "BudgetManager.db");

        /// <summary>
        /// Crea las carpetas de trabajo si no existen (base de datos, Backups y logs).
        /// Si falla, registra el error en logs/error.log en lugar de tragarlo en silencio.
        /// </summary>
        public static void EnsureDirectories()
        {
            try
            {
                Directory.CreateDirectory(DatabaseDir);
                Directory.CreateDirectory(BackupsDir);
                Directory.CreateDirectory(LogsDir);
            }
            catch (Exception ex)
            {
                try
                {
                    Directory.CreateDirectory(LogsDir);
                    File.AppendAllText(ErrorLogPath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] EnsureDirectories falló: {ex}\n");
                }
                catch { /* si no puede ni loguear, no empeorar el fallo */ }
            }
        }
    }
}
