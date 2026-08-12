using System;
using System.IO;
using System.Text.Json;

namespace BudgetManager.Models.Data
{
    /// <summary>
    /// Configuración central de la base de datos SQLite embebida. La connection string se
    /// lee de appsettings.json cuando el archivo existe; si no, se usa la ruta de respaldo
    /// (fallback) en el perfil del usuario (%LocalAppData%\DentiPlan) para no romper la app.
    /// La base de datos se crea/ubica en runtime, nunca se entrega vacía ni hardcodeada.
    /// </summary>
    public static class DatabaseConfig
    {
        /// <summary>
        /// Ruta de respaldo relativa al perfil del usuario. Se expande %LocalAppData% en runtime.
        /// Coincide con AppPaths.DatabasePath para que app y fallback apunten al mismo archivo.
        /// </summary>
        private const string FallbackDataSource = "%LocalAppData%\\DentiPlan\\BudgetManager.db";

        /// <summary>
        /// Cadena de conexión efectiva (SQLite): "Data Source=...". Lee appsettings.json si está
        /// disponible (y expande %LocalAppData%), o cae a la ruta de respaldo en el perfil del usuario.
        /// </summary>
        public static string ConnectionString
        {
            get
            {
                var desdeArchivo = LeerDesdeAppSettings();
                var cruda = string.IsNullOrWhiteSpace(desdeArchivo)
                    ? "Data Source=" + Expand(FallbackDataSource)
                    : Expand(desdeArchivo);
                return cruda;
            }
        }

        /// <summary>
        /// Expande el marcador %LocalAppData% por la ruta real del perfil del usuario.
        /// Permite que appsettings.json sea portable entre máquinas/usuarios.
        /// </summary>
        private static string Expand(string raw)
        {
            if (raw.Contains("%LocalAppData%", StringComparison.OrdinalIgnoreCase))
            {
                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return raw.Replace("%LocalAppData%", local, StringComparison.OrdinalIgnoreCase);
            }
            return raw;
        }

        private static string? LeerDesdeAppSettings()
        {
            try
            {
                // appsettings.json vive junto al ejecutable (copia en build por el csproj).
                var path = AppPaths.AppSettingsPath;
                if (!File.Exists(path))
                    return null;

                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty("ConnectionStrings", out var cs)
                    && cs.TryGetProperty("BudgetManagerDb", out var valor))
                {
                    return valor.GetString();
                }
                return null;
            }
            catch (Exception ex)
            {
                // Cualquier falla de lectura/parseo -> usar fallback, pero registrar para diagnóstico.
                try
                {
                    var logDir = AppPaths.LogsDir;
                    Directory.CreateDirectory(logDir);
                    File.AppendAllText(AppPaths.ErrorLogPath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] LeerDesdeAppSettings falló: {ex.Message}\n");
                }
                catch { /* no empeorar el fallo de config */ }
                return null;
            }
        }
    }
}
