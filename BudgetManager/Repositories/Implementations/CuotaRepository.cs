using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Exceptions;
using BudgetManager.Models.Entities;
using BudgetManager.Models.Data;
using BudgetManager.Repositories.Interfaces;

namespace BudgetManager.Repositories.Implementations
{
    public class CuotaRepository : ICuotaRepository
    {
        public async Task<IEnumerable<Cuota>> GetByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Cuotas
                    .AsNoTracking()
                    .Where(c => c.IdPresupuesto == presupuestoId)
                    .OrderBy(c => c.Id)
                    .ToListAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al obtener cuotas del presupuesto ID ({presupuestoId}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> InsertAsync(Cuota cuota, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                db.Cuotas.Add(cuota);
                await db.SaveChangesAsync();
                return cuota.Id;
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al insertar cuota.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> SoftDeleteByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var list = await db.Cuotas.Where(c => c.IdPresupuesto == presupuestoId).ToListAsync();
                foreach (var item in list)
                {
                    db.Cuotas.Remove(item);
                }
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar cuotas del presupuesto ID ({presupuestoId}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var presupuestosIds = await db.Presupuestos.Where(p => p.IdCliente == clienteId).Select(p => p.Id).ToListAsync();
                var list = await db.Cuotas.Where(c => presupuestosIds.Contains(c.IdPresupuesto)).ToListAsync();
                foreach (var item in list)
                {
                    db.Cuotas.Remove(item);
                }
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar cuotas del cliente ID ({clienteId}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }
    }
}
