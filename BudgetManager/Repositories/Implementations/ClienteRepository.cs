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
    public class ClienteRepository : IClienteRepository
    {
        public async Task<Cliente?> GetByIdAsync(int id, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Clientes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == id);
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al consultar cliente por ID ({id}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<IEnumerable<Cliente>> GetAllActiveAsync(BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Clientes
                    .AsNoTracking()
                    .OrderBy(c => c.Nombre)
                    .ToListAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al consultar clientes activos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<PagedResult<Cliente>> GetPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var query = db.Clientes.AsNoTracking().OrderBy(c => c.Nombre);
                int totalCount = await query.CountAsync();
                var items = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                return new PagedResult<Cliente>(items, totalCount, pageNumber, pageSize);
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al realizar la consulta paginada de clientes.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> InsertAsync(Cliente cliente, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                db.Clientes.Add(cliente);
                await db.SaveChangesAsync();
                return cliente.Id;
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al registrar cliente en la base de datos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> UpdateAsync(Cliente cliente, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var existing = await db.Clientes.FindAsync(cliente.Id);
                if (existing == null) return 0;

                existing.Nombre = cliente.Nombre;
                existing.Contacto = cliente.Contacto;
                existing.Dni = cliente.Dni;
                existing.Activo = cliente.Activo;

                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al actualizar cliente ID ({cliente.Id}).", ex);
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
                var existing = await db.Clientes.FindAsync(id);
                if (existing == null) return 0;

                db.Clientes.Remove(existing);
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar cliente ID ({id}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }
    }
}
