using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Data;

namespace BudgetManager.Repositories.Interfaces
{
    public interface IClienteRepository
    {
        Task<Cliente?> GetByIdAsync(int id, BudgetDbContext? context = null);
        Task<Cliente?> GetByDniAsync(string dni, BudgetDbContext? context = null);
        Task<IEnumerable<Cliente>> GetAllActiveAsync(BudgetDbContext? context = null);
        Task<PagedResult<Cliente>> GetPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null);
        Task<int> InsertAsync(Cliente cliente, BudgetDbContext? context = null);
        Task<int> UpdateAsync(Cliente cliente, BudgetDbContext? context = null);
        Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null);
    }
}
