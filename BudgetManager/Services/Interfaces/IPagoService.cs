using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services.Interfaces
{
    public interface IPagoService
    {
        Task<IEnumerable<PagoDto>> GetAllActiveAsync();
        Task<bool> RegistrarPagoAsync(CreatePagoDto dto);
        Task<IEnumerable<ReporteIngresoDto>> GetReporteIngresosAsync(int mes, int anio);
    }
}
