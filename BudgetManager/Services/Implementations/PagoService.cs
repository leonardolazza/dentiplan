using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Exceptions;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Services.Interfaces;

namespace BudgetManager.Services.Implementations
{
    public class PagoService : IPagoService
    {
        private readonly IPagoRepository _pagoRepository;
        private readonly IPresupuestoRepository _presupuestoRepository;

        public PagoService(
            IPagoRepository pagoRepository,
            IPresupuestoRepository presupuestoRepository)
        {
            _pagoRepository = pagoRepository;
            _presupuestoRepository = presupuestoRepository;
        }

        public async Task<IEnumerable<PagoDto>> GetAllActiveAsync()
        {
            var pagos = await _pagoRepository.GetAllActiveAsync();
            return pagos.Select(p => new PagoDto
            {
                Id = p.Id,
                IdPresupuesto = p.IdPresupuesto,
                MontoPagado = p.MontoPagado,
                FechaPago = p.FechaPago,
                Activo = p.Activo
            });
        }

        public async Task<bool> RegistrarPagoAsync(CreatePagoDto dto)
        {
            if (dto == null)
                throw new ValidationException("Los datos del pago no pueden ser nulos.");

            var presupuesto = await _presupuestoRepository.GetByIdAsync(dto.IdPresupuesto);
            if (presupuesto == null)
                throw new NotFoundException($"El presupuesto ID {dto.IdPresupuesto} no existe o se encuentra inactivo.");

            decimal totalPagadoAnterior = await _pagoRepository.GetTotalPagadoByPresupuestoIdAsync(dto.IdPresupuesto);
            decimal saldoRestante = presupuesto.MontoTotal - totalPagadoAnterior;

            if (dto.MontoPagado > saldoRestante)
                throw new BusinessException($"El pago ingresado (${dto.MontoPagado:N2}) supera el saldo pendiente del presupuesto (${saldoRestante:N2}).");

            var pago = new Pago
            {
                IdPresupuesto = dto.IdPresupuesto,
                MontoPagado = dto.MontoPagado,
                FechaPago = dto.FechaPago,
                Activo = true
            };

            int id = await _pagoRepository.InsertAsync(pago);
            return id > 0;
        }

        public async Task<IEnumerable<ReporteIngresoDto>> GetReporteIngresosAsync(int mes, int anio)
        {
            var pagos = await _pagoRepository.GetByMesAnioAsync(mes, anio);
            return pagos.Select(p => new ReporteIngresoDto
            {
                Id = p.Id,
                IdPresupuesto = p.IdPresupuesto,
                FechaPago = p.FechaPago,
                NombreCliente = p.Presupuesto?.Cliente?.Nombre ?? "(sin cliente)",
                Tratamiento = p.Presupuesto?.Tratamiento ?? "(sin tratamiento)",
                MontoPagado = p.MontoPagado
            });
        }

        public async Task<IEnumerable<IngresoMensualDto>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta)
        {
            if (desde > hasta)
                throw new ValidationException("La fecha 'desde' no puede ser mayor que 'hasta'.");
            return await _pagoRepository.GetIngresosPorMesAsync(desde, hasta);
        }

        public async Task<IEnumerable<PagoDto>> GetByClienteIdAsync(int clienteId)
        {
            if (clienteId <= 0)
                throw new ValidationException("ID de cliente inválido.");
            return await _pagoRepository.GetByClienteIdAsync(clienteId);
        }
    }
}
