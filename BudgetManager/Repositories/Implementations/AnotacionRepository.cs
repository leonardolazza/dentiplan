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
    public class AnotacionRepository : RepositoryBase<Anotacion>, IAnotacionRepository
    {
        public async Task<IEnumerable<Anotacion>> GetByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Anotaciones
                    .AsNoTracking()
                    .Where(a => a.IdCliente == clienteId)
                    .OrderByDescending(a => a.FechaRegistro)
                    .ToListAsync(), $"Error al consultar anotaciones del cliente ID ({clienteId}).", context);
        }

        public async Task<PagedResult<Anotacion>> GetPagedByClienteIdAsync(int clienteId, int pageNumber, int pageSize, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
            {
                var query = db.Anotaciones.AsNoTracking()
                    .Where(a => a.IdCliente == clienteId)
                    .OrderByDescending(a => a.FechaRegistro);
                int totalCount = await query.CountAsync();
                var items = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                return new PagedResult<Anotacion>(items, totalCount, pageNumber, pageSize);
            }, "Error al consultar anotaciones paginadas.", context);
        }

        public async Task<int> InsertAsync(Anotacion anotacion, BudgetDbContext? context = null)
            => await InsertInternalAsync(anotacion, context, "Error al guardar anotación.");

        public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
            => await SoftDeleteWhereInternalAsync(a => a.IdCliente == clienteId, context,
                $"Error al desactivar anotaciones del cliente ID ({clienteId}).");
    }
}
