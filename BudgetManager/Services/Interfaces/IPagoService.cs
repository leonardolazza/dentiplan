using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services.Interfaces
{
    public interface IPagoService
    {
        Task<IEnumerable<PagoDto>> GetAllActiveAsync();
        Task<bool> RegistrarPagoAsync(CreatePagoDto dto);
        Task<bool> AnularPagoAsync(int idPago);
        Task<IEnumerable<ReporteIngresoDto>> GetReporteIngresosAsync(int mes, int anio);
        Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta);
        Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int clienteId);
        Task<IEnumerable<PagoDto>> GetByPresupuestoIdAsync(int presupuestoId);
    }
}
