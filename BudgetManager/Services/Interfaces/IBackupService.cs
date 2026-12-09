using System;
using System.Threading.Tasks;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services.Interfaces
{
    public interface IBackupService
    {
        /// <summary>
        /// Genera un backup de la base de datos SQLite embebida copiando el archivo .db
        /// a la carpeta Backups/ (junto a un instructivo .txt). Devuelve OperationResult
        /// con la ruta del archivo generado. Tras copiar, purga los backups mas antiguos
        /// para que la carpeta no crezca sin limite.
        /// </summary>
        Task<OperationResult<bool>> BackupNowAsync();

        /// <summary>
        /// Backup automático: genera uno solo si nunca hubo backup o si el último tiene más de
        /// <paramref name="intervalo"/>. Ok(true) = lo generó, Ok(false) = no hacía falta.
        /// </summary>
        Task<OperationResult<bool>> BackupAutomaticoSiCorrespondeAsync(TimeSpan intervalo);

        /// <summary>Fecha del backup más reciente, o null si todavía no hay ninguno.</summary>
        DateTime? ObtenerFechaUltimoBackup();

        /// <summary>
        /// Calcula la ruta destino del backup (.db) en la carpeta Backups/, con timestamp.
        /// Expuesto para testear el armado de la ruta sin copiar el archivo.
        /// </summary>
        string BuildBackupTarget();

        /// <summary>
        /// Exporta un backup completo (con checkpoint WAL) a una ruta elegida por el usuario
        /// (p.ej. pendrive, carpeta sincronizada de Drive/OneDrive).
        /// </summary>
        Task<OperationResult<bool>> ExportarBackupAAsync(string rutaDestino);

        /// <summary>
        /// Restaura la base de datos desde un archivo .db de backup elegido por el usuario.
        /// Valida primero que el archivo exista, sea una base SQLite íntegra (PRAGMA integrity_check)
        /// y contenga las tablas del dominio; luego genera un backup preventivo de la base actual y
        /// la reemplaza de forma atómica.
        /// </summary>
        Task<OperationResult<bool>> RestaurarBackupDesdeAsync(string rutaOrigen);

        /// <summary>
        /// Verifica si un archivo .db es una base de datos SQLite válida e íntegra de DentiPlan.
        /// </summary>
        bool ValidarArchivoBackup(string rutaArchivo, out string motivoError);
    }
}
