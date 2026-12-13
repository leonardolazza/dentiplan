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
    public class PresupuestoRepository : RepositoryBase<Presupuesto>, IPresupuestoRepository
    {
        public async Task<Presupuesto?> GetByIdAsync(int id, BudgetDbContext? context = null)
            => await GetByIdInternalAsync(id, context, $"Error al consultar presupuesto por ID ({id}).");

        public async Task<IEnumerable<Presupuesto>> GetAllActiveAsync(BudgetDbContext? context = null)
            => await GetAllInternalAsync(null, context, "Error al consultar presupuestos activos.");

        public async Task<IEnumerable<PresupuestoDetalleDto>> GetDetallesActiveAsync(BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Presupuestos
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
                        Estado = p.Estado,
                        ValidezDias = p.ValidezDias ?? 15,
                        FechaCreacion = p.FechaCreacion,
                        MontoTotal = p.MontoTotal,
                        TotalPagado = p.Pagos.Sum(pg => (decimal?)pg.MontoPagado) ?? 0m,
                        MesAviso = p.MesAviso,
                        // Plan de pagos para el encabezado (pagos atrasados / vencen esta semana).
                        Cuotas = p.Cuotas
                            .Select(c => new CuotaResumenDto { Concepto = c.Concepto, FechaLimite = c.FechaLimite, Monto = c.Monto })
                            .ToList()
                    })
                    .ToListAsync(), "Error al obtener el listado detallado de presupuestos.", context);
        }

        public async Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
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
                        Estado = p.Estado,
                        ValidezDias = p.ValidezDias ?? 15,
                        FechaCreacion = p.FechaCreacion,
                        MontoTotal = p.MontoTotal,
                        TotalPagado = p.Pagos.Sum(pg => (decimal?)pg.MontoPagado) ?? 0m,
                        MesAviso = p.MesAviso
                    })
                    .ToListAsync();

                return new PagedResult<PresupuestoDetalleDto>(items, totalCount, pageNumber, pageSize);
            }, "Error al realizar la consulta paginada de presupuestos.", context);
        }

        public async Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync(int mes, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Presupuestos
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
                        Estado = p.Estado,
                        ValidezDias = p.ValidezDias ?? 15,
                        FechaCreacion = p.FechaCreacion,
                        MontoTotal = p.MontoTotal,
                        TotalPagado = p.Pagos.Sum(pg => (decimal?)pg.MontoPagado) ?? 0m,
                        MesAviso = p.MesAviso
                    })
                    .ToListAsync(), $"Error al consultar alertas para el mes ({mes}).", context);
        }

        public async Task<int> InsertAsync(Presupuesto presupuesto, BudgetDbContext? context = null)
            => await InsertInternalAsync(presupuesto, context, "Error al registrar presupuesto en la base de datos.");

        public async Task<int> UpdateAsync(Presupuesto presupuesto, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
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
            }, $"Error al actualizar presupuesto ID ({presupuesto.Id}).", context);
        }

        public async Task<int> SoftDeleteAsync(int id, BudgetDbContext? context = null)
            => await SoftDeleteInternalAsync(id, context, $"Error al desactivar presupuesto ID ({id}).");

        public async Task<int> SoftDeleteByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
        {
            // ID-029: misma logica que el cascade centralizado del DbContext.
            return await ExecuteAsync(async db =>
                await db.Presupuestos
                    .IgnoreQueryFilters()
                    .Where(p => p.IdCliente == clienteId && p.Activo)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Activo, false)),
                $"Error al desactivar presupuestos del cliente ID ({clienteId}).", context);
        }

        public async Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Presupuestos
                    .AsNoTracking()
                    .Where(p => p.Activo && p.IdCliente == clienteId)
                    .OrderByDescending(p => p.Id)
                    .Select(p => new PresupuestoDetalleDto
                    {
                        Id = p.Id,
                        IdCliente = p.IdCliente,
                        Dni = p.Cliente!.Dni,
                        Cliente = p.Cliente.Nombre,
                        Contacto = p.Cliente.Contacto,
                        Descripcion = p.Descripcion,
                        Estado = p.Estado,
                        ValidezDias = p.ValidezDias ?? 15,
                        FechaCreacion = p.FechaCreacion,
                        MontoTotal = p.MontoTotal,
                        TotalPagado = p.Pagos.Sum(pg => (decimal?)pg.MontoPagado) ?? 0m,
                        MesAviso = p.MesAviso
                    })
                    .ToListAsync(), $"Error al consultar presupuestos del cliente ID ({clienteId}).", context);
        }
    }
}
