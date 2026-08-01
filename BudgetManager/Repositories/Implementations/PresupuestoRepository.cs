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
    public class PresupuestoRepository : IPresupuestoRepository
    {
        public async Task<Presupuesto?> GetByIdAsync(int id, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Presupuestos
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == id);
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al consultar presupuesto por ID ({id}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<IEnumerable<Presupuesto>> GetAllActiveAsync(BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Presupuestos
                    .AsNoTracking()
                    .ToListAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al consultar presupuestos activos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<IEnumerable<PresupuestoDetalleDto>> GetDetallesActiveAsync(BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Presupuestos
                    .AsNoTracking()
                    .OrderByDescending(p => p.Id)
                    .Select(p => new PresupuestoDetalleDto
                    {
                        Id = p.Id,
                        IdCliente = p.IdCliente,
                        Dni = p.Cliente!.Dni,
                        Cliente = p.Cliente.Nombre,
                        Contacto = p.Cliente.Contacto,
                        Descripcion = p.Descripcion,
                        MontoTotal = p.MontoTotal,
                        TotalPagado = p.Pagos.Sum(pg => (decimal?)pg.MontoPagado) ?? 0m,
                        MesAviso = p.MesAviso
                    })
                    .ToListAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al obtener el listado detallado de presupuestos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var query = db.Presupuestos
                    .AsNoTracking()
                    .OrderByDescending(p => p.Id);

                int totalCount = await query.CountAsync();

                var items = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .Select(p => new PresupuestoDetalleDto
                    {
                        Id = p.Id,
                        IdCliente = p.IdCliente,
                        Dni = p.Cliente!.Dni,
                        Cliente = p.Cliente.Nombre,
                        Contacto = p.Cliente.Contacto,
                        Descripcion = p.Descripcion,
                        MontoTotal = p.MontoTotal,
                        TotalPagado = p.Pagos.Sum(pg => (decimal?)pg.MontoPagado) ?? 0m,
                        MesAviso = p.MesAviso
                    })
                    .ToListAsync();

                return new PagedResult<PresupuestoDetalleDto>(items, totalCount, pageNumber, pageSize);
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al realizar la consulta paginada de presupuestos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync(int mes, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                return await db.Presupuestos
                    .AsNoTracking()
                    .Where(p => p.MesAviso == mes)
                    .OrderByDescending(p => p.Id)
                    .Select(p => new PresupuestoDetalleDto
                    {
                        Id = p.Id,
                        IdCliente = p.IdCliente,
                        Dni = p.Cliente!.Dni,
                        Cliente = p.Cliente.Nombre,
                        Contacto = p.Cliente.Contacto,
                        Descripcion = p.Descripcion,
                        MontoTotal = p.MontoTotal,
                        TotalPagado = p.Pagos.Sum(pg => (decimal?)pg.MontoPagado) ?? 0m,
                        MesAviso = p.MesAviso
                    })
                    .ToListAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al consultar alertas para el mes ({mes}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> InsertAsync(Presupuesto presupuesto, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                db.Presupuestos.Add(presupuesto);
                await db.SaveChangesAsync();
                return presupuesto.Id;
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException("Error al registrar presupuesto en la base de datos.", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }

        public async Task<int> UpdateAsync(Presupuesto presupuesto, BudgetDbContext? context = null)
        {
            bool isLocal = context == null;
            var db = context ?? new BudgetDbContext();
            try
            {
                var existing = await db.Presupuestos.FindAsync(presupuesto.Id);
                if (existing == null) return 0;

                existing.Descripcion = presupuesto.Descripcion;
                existing.MontoTotal = presupuesto.MontoTotal;
                existing.MesAviso = presupuesto.MesAviso;
                existing.Tratamiento = presupuesto.Tratamiento;
                existing.Estado = presupuesto.Estado;
                existing.Doctor = presupuesto.Doctor;
                existing.ValidezDias = presupuesto.ValidezDias;
                existing.Activo = presupuesto.Activo;

                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al actualizar presupuesto ID ({presupuesto.Id}).", ex);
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
                var existing = await db.Presupuestos.FindAsync(id);
                if (existing == null) return 0;

                db.Presupuestos.Remove(existing);
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar presupuesto ID ({id}).", ex);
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
                var list = await db.Presupuestos.Where(p => p.IdCliente == clienteId).ToListAsync();
                foreach (var item in list)
                {
                    db.Presupuestos.Remove(item);
                }
                return await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not RepositoryException)
            {
                throw new RepositoryException($"Error al desactivar presupuestos del cliente ID ({clienteId}).", ex);
            }
            finally
            {
                if (isLocal) await db.DisposeAsync();
            }
        }
    }
}
