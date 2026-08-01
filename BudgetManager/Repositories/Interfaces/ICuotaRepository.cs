using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.Entities;
using BudgetManager.Models.Data;

namespace BudgetManager.Repositories.Interfaces
{
    public interface ICuotaRepository
    {
        Task<IEnumerable<Cuota>> GetByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null);
        Task<int> InsertAsync(Cuota cuota, BudgetDbContext? context = null);
        Task<int> SoftDeleteByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null);
        Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null);
    }
}
