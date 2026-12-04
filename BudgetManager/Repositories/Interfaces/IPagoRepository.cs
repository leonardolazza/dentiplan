using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Data;

namespace BudgetManager.Repositories.Interfaces
{
    public interface IPagoRepository
    {
        Task<Pago?> GetByIdAsync(int id, BudgetDbContext? context = null);
        Task<IEnumerable<Pago>> GetAllActiveAsync(BudgetDbContext? context = null);
        Task<PagedResult<Pago>> GetPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null);
        Task<decimal> GetTotalPagadoByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null);
        Task<IEnumerable<Pago>> GetByMesAnioAsync(int mes, int anio, BudgetDbContext? context = null);
        Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta, BudgetDbContext? context = null);
        Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int clienteId, BudgetDbContext? context = null);
        Task<IEnumerable<PagoDto>> GetByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null);
        Task<int> InsertAsync(Pago pago, BudgetDbContext? context = null);
        Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null);
        Task<int> SoftDeleteByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null);
        Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null);
    }
}
