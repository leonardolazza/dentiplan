using System.Threading.Tasks;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services.Interfaces
{
    public interface IBackupService
    {
        /// <summary>
        /// Genera un backup de la base de datos (volcado .bak) en la carpeta Backups/
        /// junto al ejecutable, invocando sqlcmd. Devuelve OperationResult con la ruta.
        /// </summary>
        Task<OperationResult<bool>> BackupNowAsync();

        /// <summary>
        /// Calcula el servidor, la base de datos y la ruta destino del .bak a partir de
        /// la connection string. Expuesto para testear el armado del comando sin ejecutar sqlcmd.
        /// </summary>
        (string Server, string Database, string BakPath) BuildBackupTarget();
    }
}
