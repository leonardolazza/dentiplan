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
        /// Calcula la ruta destino del backup (.db) en la carpeta Backups/, con timestamp.
        /// Expuesto para testear el armado de la ruta sin copiar el archivo.
        /// </summary>
        string BuildBackupTarget();
    }
}
