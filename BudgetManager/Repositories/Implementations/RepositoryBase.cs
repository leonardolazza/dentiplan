using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Exceptions;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;

namespace BudgetManager.Repositories.Implementations
{
    /// <summary>
    /// Base genérica para repositorios que centraliza el ciclo de vida del DbContext
    /// (contexto compartido vs. local) y el manejo uniforme de errores como RepositoryException.
    /// Los repositorios concretos heredan de esta clase y delegan, conservando las firmas
    /// de sus interfaces (incluido el parámetro opcional context = null).
    /// </summary>
    public abstract class RepositoryBase<T> where T : class
    {
        /// <summary>
        /// Ejecuta una operación sobre el DbContext, reutilizando el contexto recibido o creando
        /// uno efímero si no se pasó. Envuelve cualquier excepción (salvo RepositoryException) en
        /// un RepositoryException con el mensaje indicado, y libera el contexto efímero.
        /// </summary>
        protected async Task<TResult> ExecuteAsync<TResult>(
            Func<BudgetDbContext, Task<TResult>> operation,
            string errorMessage,
            BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await operation(db);
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException(errorMessage, ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        protected Task<T?> GetByIdInternalAsync(int id, BudgetDbContext? context, string message)
            => ExecuteAsync(db => db.Set<T>().AsNoTracking()
                .FirstOrDefaultAsync(e => EF.Property<int>(e, "Id") == id), message, context);

        protected Task<IEnumerable<T>> GetAllInternalAsync(
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy,
            BudgetDbContext? context,
            string message)
            => ExecuteAsync(async db =>
            {
                IQueryable<T> query = db.Set<T>().AsNoTracking();
                if (orderBy != null) query = orderBy(query);
                return (IEnumerable<T>)await query.ToListAsync();
            }, message, context);

        protected Task<PagedResult<T>> GetPagedInternalAsync(
            int pageNumber,
            int pageSize,
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy,
            BudgetDbContext? context,
            string message)
            => ExecuteAsync(async db =>
            {
                IQueryable<T> query = db.Set<T>().AsNoTracking();
                if (orderBy != null) query = orderBy(query);
                int totalCount = await query.CountAsync();
                var items = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();
                return new PagedResult<T>(items, totalCount, pageNumber, pageSize);
            }, message, context);

        protected Task<int> InsertInternalAsync(T entity, BudgetDbContext? context, string message)
            => ExecuteAsync(async db =>
            {
                db.Set<T>().Add(entity);
                await db.SaveChangesAsync();
                return (int)db.Entry(entity).Property("Id").CurrentValue!;
            }, message, context);

        protected Task<int> SoftDeleteInternalAsync(int id, BudgetDbContext? context, string message)
            => ExecuteAsync(async db =>
            {
                var existing = await db.Set<T>().FindAsync(id);
                if (existing == null) return 0;
                db.Set<T>().Remove(existing);
                return await db.SaveChangesAsync();
            }, message, context);

        protected Task<int> SoftDeleteWhereInternalAsync(
            Expression<Func<T, bool>> predicate,
            BudgetDbContext? context,
            string message)
            => ExecuteAsync(async db =>
            {
                var list = await db.Set<T>().Where(predicate).ToListAsync();
                foreach (var item in list) db.Set<T>().Remove(item);
                return await db.SaveChangesAsync();
            }, message, context);
    }
}
