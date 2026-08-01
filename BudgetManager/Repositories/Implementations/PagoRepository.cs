using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Exceptions;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Data;
using BudgetManager.Repositories.Interfaces;

namespace BudgetManager.Repositories.Implementations
{
    public class PagoRepository : IPagoRepository
    {
        public async Task<Pago?> GetByIdAsync(int id, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Pagos
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == id);
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al consultar pago por ID ({id}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<IEnumerable<Pago>> GetAllActiveAsync(BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Pagos
                    .AsNoTracking()
                    .ToListAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al consultar pagos activos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<PagedResult<Pago>> GetPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var query = db.Pagos.AsNoTracking().OrderByDescending(p => p.FechaPago);
                int totalCount = await query.CountAsync();
                var items = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                return new PagedResult<Pago>(items, totalCount, pageNumber, pageSize);
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al realizar la consulta paginada de pagos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<decimal> GetTotalPagadoByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Pagos
                    .AsNoTracking()
                    .Where(p => p.IdPresupuesto == presupuestoId)
                    .SumAsync(p => (decimal?)p.MontoPagado) ?? 0m;
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al calcular total pagado del presupuesto ID ({presupuestoId}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> InsertAsync(Pago pago, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                db.Pagos.Add(pago);
                await db.SaveChangesAsync();
                return pago.Id;
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al registrar pago en la base de datos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var existing = await db.Pagos.FindAsync(id);
                if (existing == null) return 0;

                db.Pagos.Remove(existing);
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar pago ID ({id}).", ex);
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
                var list = await db.Pagos.Where(p => p.IdPresupuesto == presupuestoId).ToListAsync();
                foreach (var item in list)
                {
                    db.Pagos.Remove(item);
                }
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar pagos del presupuesto ID ({presupuestoId}).", ex);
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
                var list = await db.Pagos.Where(p => presupuestosIds.Contains(p.IdPresupuesto)).ToListAsync();
                foreach (var item in list)
                {
                    db.Pagos.Remove(item);
                }
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar pagos del cliente ID ({clienteId}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }
    }
}
