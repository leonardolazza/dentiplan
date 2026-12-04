using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Services.Interfaces
{
    public interface IClienteService
    {
        Task<ClienteDto?> GetByIdAsync(int id);
        Task<ClienteDto?> GetByDniAsync(string dni);
        Task<IEnumerable<ClienteDto>> GetAllActiveAsync();
        Task<int> GuardarClienteAsync(CreateClienteDto dto);
        Task<int> ModificarDniClienteAsync(int idCliente, string nuevoDni);
        Task<bool> EliminarClienteCascadaAsync(int idCliente);
    }
}
