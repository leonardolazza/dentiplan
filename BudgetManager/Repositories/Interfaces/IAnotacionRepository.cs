using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Data;

namespace BudgetManager.Repositories.Interfaces
{
    public interface IAnotacionRepository
    {
        Task<IEnumerable<Anotacion>> GetByClienteIdAsync(int clienteId, BudgetDbContext? context = null);
        Task<PagedResult<Anotacion>> GetPagedByClienteIdAsync(int clienteId, int pageNumber, int pageSize, BudgetDbContext? context = null);
        Task<int> InsertAsync(Anotacion anotacion, BudgetDbContext? context = null);
        Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null);

        /// <summary>Actualiza texto, tipo, alerta y fecha de modificación. Devuelve filas afectadas (0 si no existe o está borrada).</summary>
        Task<int> UpdateAsync(Anotacion anotacion, BudgetDbContext? context = null);

        /// <summary>Borrado lógico de una sola nota. Devuelve filas afectadas (0 si no existe o ya estaba borrada).</summary>
        Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null);
    }
}
