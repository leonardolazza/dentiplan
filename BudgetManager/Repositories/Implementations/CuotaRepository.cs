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
    public class CuotaRepository : RepositoryBase<Cuota>, ICuotaRepository
    {
        public async Task<IEnumerable<Cuota>> GetByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Cuotas
                    .AsNoTracking()
                    .Where(c => c.IdPresupuesto == presupuestoId)
                    .OrderBy(c => c.Id)
                    .ToListAsync(), $"Error al obtener cuotas del presupuesto ID ({presupuestoId}).", context);
        }

        public async Task<int> InsertAsync(Cuota cuota, BudgetDbContext? context = null)
            => await InsertInternalAsync(cuota, context, "Error al insertar cuota.");

        public async Task<int> SoftDeleteByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
            => await SoftDeleteWhereInternalAsync(c => c.IdPresupuesto == presupuestoId, context,
                $"Error al desactivar cuotas del presupuesto ID ({presupuestoId}).");

        public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
            {
                var presupuestosIds = await db.Presupuestos.Where(p => p.IdCliente == clienteId).Select(p => p.Id).ToListAsync();
                var list = await db.Cuotas.Where(c => presupuestosIds.Contains(c.IdPresupuesto)).ToListAsync();
                foreach (var item in list) db.Cuotas.Remove(item);
                return await db.SaveChangesAsync();
            }, $"Error al desactivar cuotas del cliente ID ({clienteId}).", context);
        }
    }
}
