using System;
using System.IO;
using System.Text.Json;

namespace BudgetManager.Models.Data
{
    /// <summary>
    /// Configuración central de la base de datos. La connection string se lee de
    /// appsettings.json cuando el archivo existe; si no, se usa el valor de respaldo
    /// (fallback) para no romper la app ni los tests.
    /// </summary>
    public static class DatabaseConfig
    {
        /// <summary>
        /// Cadena de conexión de respaldo (hardcodeada). Se usa cuando no se encuentra
        /// appsettings.json o no tiene la clave ConnectionStrings:BudgetManagerDb.
        /// </summary>
        private const string FallbackConnectionString =
            @"Server=.\SQLEXPRESS;Database=BudgetManagerDb;Trusted_Connection=True;TrustServerCertificate=True;";

        /// <summary>
        /// Cadena de conexión efectiva: lee appsettings.json si está disponible,
        /// o cae al valor de respaldo.
        /// </summary>
        public static string ConnectionString
        {
            get
            {
                var desdeArchivo = LeerDesdeAppSettings();
                return string.IsNullOrWhiteSpace(desdeArchivo) ? FallbackConnectionString : desdeArchivo;
            }
        }

        private static string? LeerDesdeAppSettings()
        {
            try
            {
                // appsettings.json vive junto al ejecutable (copia en build por el csproj).
                var baseDir = AppContext.BaseDirectory;
                var path = Path.Combine(baseDir, "appsettings.json");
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
            catch
            {
                // Cualquier falla de lectura/parseo -> usar fallback.
                return null;
            }
        }
    }
}
