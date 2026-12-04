using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;
using BudgetManager.Repositories.Interfaces;

namespace BudgetManager.Repositories.Implementations
{
    public class ClienteRepository : RepositoryBase<Cliente>, IClienteRepository
    {
        public async Task<Cliente?> GetByIdAsync(int id, BudgetDbContext? context = null)
            => await GetByIdInternalAsync(id, context, $"Error al consultar cliente por ID ({id}).");

        public async Task<Cliente?> GetByDniAsync(string dni, BudgetDbContext? context = null)
        {
            if (string.IsNullOrWhiteSpace(dni)) return null;
            string buscado = dni.Trim();
            return await ExecuteAsync(async db =>
                await db.Clientes
                    .OrderByDescending(c => c.Id)
                    .FirstOrDefaultAsync(c => c.Dni == buscado),
                $"Error al consultar cliente por DNI ({buscado}).", context);
        }

        public async Task<IEnumerable<Cliente>> GetAllActiveAsync(BudgetDbContext? context = null)
            => await GetAllInternalAsync(q => q.OrderBy(c => c.Nombre), context, "Error al consultar clientes activos.");

        public async Task<PagedResult<Cliente>> GetPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null)
            => await GetPagedInternalAsync(pageNumber, pageSize, q => q.OrderBy(c => c.Nombre), context,
                "Error al realizar la consulta paginada de clientes.");

        public async Task<int> InsertAsync(Cliente cliente, BudgetDbContext? context = null)
            => await InsertInternalAsync(cliente, context, "Error al registrar cliente en la base de datos.");

        public async Task<int> UpdateAsync(Cliente cliente, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
            {
                var existing = await db.Clientes.FindAsync(cliente.Id);
                if (existing == null) return 0;

                existing.Nombre = cliente.Nombre;
                existing.Contacto = cliente.Contacto;
                existing.Dni = cliente.Dni;
                existing.Activo = cliente.Activo;

                return await db.SaveChangesAsync();
            }, $"Error al actualizar cliente ID ({cliente.Id}).", context);
        }

        public async Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null)
            => await SoftDeleteInternalAsync(id, context, $"Error al desactivar cliente ID ({id}).");
    }
}
