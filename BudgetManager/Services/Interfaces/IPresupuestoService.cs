using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services.Interfaces
{
    public interface IPresupuestoService
    {
        Task<PresupuestoDto?> GetByIdAsync(int id);
        Task<IEnumerable<PresupuestoDetalleDto>> GetListadoGeneralAsync();
        Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize);
        Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync();
        Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int clienteId);
        Task<IEnumerable<CuotaPorVencerDto>> GetCuotasPorVencerAsync(DateTime desde, DateTime hasta);
        Task<int> GuardarPresupuestoAsync(CreatePresupuestoDto dto);
        Task<int> GuardarUnificadoAsync(CreatePresupuestoUnificadoDto dto);
        Task<bool> ActualizarPresupuestoAsync(UpdatePresupuestoDto dto);
        Task<decimal> ObtenerSaldoRestanteAsync(int idPresupuesto);
        Task<bool> EliminarPresupuestoAsync(int idPresupuesto);
        Task<IEnumerable<CuotaDto>> ObtenerCuotasPorPresupuestoIdAsync(int presupuestoId);
    }
}
