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
    public class AnotacionRepository : IAnotacionRepository
    {
        public async Task<IEnumerable<Anotacion>> GetByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Anotaciones
                    .AsNoTracking()
                    .Where(a => a.IdCliente == clienteId)
                    .OrderByDescending(a => a.FechaRegistro)
                    .ToListAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al consultar anotaciones del cliente ID ({clienteId}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<PagedResult<Anotacion>> GetPagedByClienteIdAsync(int clienteId, int pageNumber, int pageSize, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var query = db.Anotaciones.AsNoTracking().Where(a => a.IdCliente == clienteId).OrderByDescending(a => a.FechaRegistro);
                int totalCount = await query.CountAsync();
                var items = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                return new PagedResult<Anotacion>(items, totalCount, pageNumber, pageSize);
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al consultar anotaciones paginadas.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> InsertAsync(Anotacion anotacion, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                db.Anotaciones.Add(anotacion);
                await db.SaveChangesAsync();
                return anotacion.Id;
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al guardar anotación.", ex);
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
                var list = await db.Anotaciones.Where(a => a.IdCliente == clienteId).ToListAsync();
                foreach (var item in list)
                {
                    db.Anotaciones.Remove(item);
                }
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar anotaciones del cliente ID ({clienteId}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }
    }
}
