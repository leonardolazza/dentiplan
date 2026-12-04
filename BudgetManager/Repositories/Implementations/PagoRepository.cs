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
            // Filtro SARGable por rango de fechas: [inicioMes, inicioMesSiguiente).
            // Evita p.FechaPago.Month/.Year (no usa índice) y permite aprovechar el índice
            // de fecha_pago (ID-008).
            var inicioMes = new DateTime(anio, mes, 1);
            var inicioMesSiguiente = inicioMes.AddMonths(1);

            return await ExecuteAsync(async db =>
                await db.Pagos
                    .AsNoTracking()
                    .Include(p => p.Presupuesto!)
                        .ThenInclude(pr => pr!.Cliente!)
                    .Where(p => p.Activo
                                && p.FechaPago >= inicioMes
                                && p.FechaPago < inicioMesSiguiente)
                    .OrderBy(p => p.FechaPago)
                    .ToListAsync(),
                $"Error al consultar pagos del mes {mes}/{anio}.", context);
        }

        public async Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Pagos
                    .AsNoTracking()
                    .Where(p => p.Activo && p.FechaPago >= desde && p.FechaPago <= hasta)
                    .GroupBy(p => new { p.FechaPago.Year, p.FechaPago.Month })
                    .Select(g => new IngresoMensualDto
                    {
                        Anio = g.Key.Year,
                        Mes = g.Key.Month,
                        Total = g.Sum(p => (decimal?)p.MontoPagado) ?? 0m
                    })
                    .OrderBy(g => g.Anio).ThenBy(g => g.Mes)
                    .ToListAsync(),
                $"Error al consultar ingresos por mes entre {desde:d} y {hasta:d}.", context);
        }

        public async Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int clienteId, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Pagos
                    .AsNoTracking()
                    .Include(p => p.Presupuesto!)
                    .Where(p => p.Activo && p.Presupuesto != null && p.Presupuesto.IdCliente == clienteId)
                    .OrderByDescending(p => p.FechaPago)
                    .Select(p => new PagoDto
                    {
                        Id = p.Id,
                        IdPresupuesto = p.IdPresupuesto,
                        MontoPagado = p.MontoPagado,
                        FechaPago = p.FechaPago,
                        Modalidad = string.IsNullOrEmpty(p.Modalidad) ? "Efectivo" : p.Modalidad,
                        Activo = p.Activo
                    })
                    .ToListAsync(),
                $"Error al consultar pagos del cliente ID ({clienteId}).", context);
        }

        public async Task<IEnumerable<PagoDto>> GetByPresupuestoIdAsync(int presupuestoId, BudgetDbContext? context = null)
        {
            return await ExecuteAsync(async db =>
                await db.Pagos
                    .AsNoTracking()
                    .Where(p => p.Activo && p.IdPresupuesto == presupuestoId)
                    .OrderByDescending(p => p.FechaPago)
                    .ThenByDescending(p => p.Id)
                    .Select(p => new PagoDto
                    {
                        Id = p.Id,
                        IdPresupuesto = p.IdPresupuesto,
                        MontoPagado = p.MontoPagado,
                        FechaPago = p.FechaPago,
                        Modalidad = string.IsNullOrEmpty(p.Modalidad) ? "Efectivo" : p.Modalidad,
                        Activo = p.Activo
                    })
                    .ToListAsync(),
                $"Error al consultar pagos del presupuesto ID ({presupuestoId}).", context);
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
            // ID-029: misma logica que el cascade centralizado del DbContext
            // (SoftDeleteClienteChildren): ExecuteUpdate sobre las filas Activas, sin materializar.
            return await ExecuteAsync(async db =>
            {
                var presupuestosIds = await db.Presupuestos
                    .IgnoreQueryFilters()
                    .Where(p => p.IdCliente == clienteId)
                    .Select(p => p.Id).ToListAsync();
                if (presupuestosIds.Count == 0) return 0;
                return await db.Pagos
                    .IgnoreQueryFilters()
                    .Where(p => presupuestosIds.Contains(p.IdPresupuesto) && p.Activo)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Activo, false));
            }, $"Error al desactivar pagos del cliente ID ({clienteId}).", context);
        }
    }
}
