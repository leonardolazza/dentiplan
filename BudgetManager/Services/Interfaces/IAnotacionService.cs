using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services.Interfaces
{
    public interface IAnotacionService
    {
        Task<IEnumerable<AnotacionDto>> GetByClienteIdAsync(int clienteId);
        Task<int> AgregarAnotacionAsync(CreateAnotacionDto dto);
        Task EditarAnotacionAsync(UpdateAnotacionDto dto);
        Task EliminarAnotacionAsync(int id);
    }
}
