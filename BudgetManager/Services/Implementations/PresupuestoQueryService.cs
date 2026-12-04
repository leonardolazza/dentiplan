using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Exceptions;

namespace BudgetManager.Services.Implementations
{
    /// <summary>
    /// Responsabilidad de solo lectura de presupuestos y sus cuotas.
    /// No participa de transacciones de escritura.
    /// </summary>
    public class PresupuestoQueryService
    {
        private readonly IPresupuestoRepository _presupuestoRepository;
        private readonly ICuotaRepository _cuotaRepository;

        public PresupuestoQueryService(
            IPresupuestoRepository presupuestoRepository,
            ICuotaRepository cuotaRepository)
        {
            _presupuestoRepository = presupuestoRepository;
            _cuotaRepository = cuotaRepository;
        }

        public async Task<PresupuestoDto?> GetByIdAsync(int id)
        {
            if (id <= 0)
                throw new ValidationException("El ID del presupuesto debe ser mayor a cero.");

            var p = await _presupuestoRepository.GetByIdAsync(id);
            if (p == null) return null;

            return new PresupuestoDto
            {
                Id = p.Id,
                IdCliente = p.IdCliente,
                Descripcion = p.Descripcion,
                MontoTotal = p.MontoTotal,
                MesAviso = p.MesAviso,
                Tratamiento = p.Tratamiento,
                Estado = p.Estado,
                Doctor = p.Doctor,
                ValidezDias = p.ValidezDias ?? 15,
                FechaCreacion = p.FechaCreacion,
                Activo = p.Activo
            };
        }

        public async Task<IEnumerable<CuotaDto>> ObtenerCuotasPorPresupuestoIdAsync(int presupuestoId)
        {
            if (presupuestoId <= 0)
                throw new ValidationException("El ID del presupuesto debe ser mayor a cero.");

            var cuotas = await _cuotaRepository.GetByPresupuestoIdAsync(presupuestoId);
            return cuotas.Select(c => new CuotaDto
            {
                Id = c.Id,
                IdPresupuesto = c.IdPresupuesto,
                Concepto = c.Concepto,
                FechaLimite = c.FechaLimite,
                Monto = c.Monto,
                Modalidad = c.Modalidad,
                Activo = c.Activo
            });
        }

        public async Task<IEnumerable<PresupuestoDetalleDto>> GetListadoGeneralAsync()
        {
            return await _presupuestoRepository.GetDetallesActiveAsync();
        }

        public async Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            return await _presupuestoRepository.GetDetallesPagedAsync(pageNumber, pageSize);
        }

        public async Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync()
        {
            int mesActual = DateTime.Now.Month;
            return await _presupuestoRepository.GetAlertasMesActualAsync(mesActual);
        }
    }
}
