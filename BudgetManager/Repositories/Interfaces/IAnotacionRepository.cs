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
    }
}
