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
    public class PagoRepository : RepositoryBase<Pago>, IPagoRepository
    {
        public async Task<Pago?> GetByIdAsync(int id, BudgetDbContext? context = null)
            => await GetByIdInternalAsync(id, context, $"Error al consultar pago por ID ({id}).");

        public async Task<IEnumerable<Pago>> GetAllActiveAsync(BudgetDbContext? context = null)
            => await GetAllInternalAsync(null, context, "Error al consultar pagos activos.");

        public async Task<PagedResult<Pago>> GetPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null)
            => await GetPagedInternalAsync(pageNumber, pageSize, q => q.OrderByDescending(p => p.FechaPago), context,
                "Error al realizar la consulta paginada de pagos.");

        public async Task<decimal> GetTotalPagadoByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Pagos
                    .AsNoTracking()
                    .Where(p => p.IdPresupuesto == presupuestoId)
                    .SumAsync(p => (decimal?)p.MontoPagado) ?? 0m,
                $"Error al calcular total pagado del presupuesto ID ({presupuestoId}).", context);
        }

        public async Task<IEnumerable<Pago>> GetByMesAnioAsync(int mes, int anio, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Pagos
                    .AsNoTracking()
                    .Include(p => p.Presupuesto!)
                        .ThenInclude(pr => pr!.Cliente!)
                    .Where(p => p.Activo
                                && p.FechaPago.Month == mes
                                && p.FechaPago.Year == anio)
                    .OrderBy(p => p.FechaPago)
                    .ToListAsync(),
                $"Error al consultar pagos del mes {mes}/{anio}.", context);
        }

        public async Task<int> InsertAsync(Pago pago, BudgetDbContext? context = null)
            => await InsertInternalAsync(pago, context, "Error al registrar pago en la base de datos.");

        public async Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null)
            => await SoftDeleteInternalAsync(id, context, $"Error al desactivar pago ID ({id}).");

        public async Task<int> SoftDeleteByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
            => await SoftDeleteWhereInternalAsync(p => p.IdPresupuesto == presupuestoId, context,
                $"Error al desactivar pagos del presupuesto ID ({presupuestoId}).");

        public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
            {
                var presupuestosIds = await db.Presupuestos.Where(p => p.IdCliente == clienteId).Select(p => p.Id).ToListAsync();
                var list = await db.Pagos.Where(p => presupuestosIds.Contains(p.IdPresupuesto)).ToListAsync();
                foreach (var item in list) db.Pagos.Remove(item);
                return await db.SaveChangesAsync();
            }, $"Error al desactivar pagos del cliente ID ({clienteId}).", context);
        }
    }
}
