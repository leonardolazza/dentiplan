using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Data;

namespace BudgetManager.Repositories.Interfaces
{
    public interface IPresupuestoRepository
    {
        Task<Presupuesto?> GetByIdAsync(int id, BudgetDbContext? context = null);
        Task<IEnumerable<Presupuesto>> GetAllActiveAsync(BudgetDbContext? context = null);
        Task<IEnumerable<PresupuestoDetalleDto>> GetDetallesActiveAsync(BudgetDbContext? context = null);
        Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null);
        Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync(int mes, BudgetDbContext? context = null);
        Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int clienteId, BudgetDbContext? context = null);
        Task<IEnumerable<CuotaPorVencerDto>> GetCuotasPorVencerAsync(DateTime desde, DateTime hasta, BudgetDbContext? context = null);
        Task<int> InsertAsync(Presupuesto presupuesto, BudgetDbContext? context = null);
        Task<int> UpdateAsync(Presupuesto presupuesto, BudgetDbContext? context = null);
        Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null);
        Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null);
    }
}
