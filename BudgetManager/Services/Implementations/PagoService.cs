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
        private readonly IUnitOfWorkFactory _uowFactory;

        public PagoService(
            IPagoRepository pagoRepository,
            IPresupuestoRepository presupuestoRepository,
            IUnitOfWorkFactory uowFactory)
        {
            _pagoRepository = pagoRepository;
            _presupuestoRepository = presupuestoRepository;
            _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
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
                Modalidad = string.IsNullOrEmpty(p.Modalidad) ? "Efectivo" : p.Modalidad,
                Activo = p.Activo
            });
        }

        public async Task<bool> RegistrarPagoAsync(CreatePagoDto dto)
        {
            if (dto == null)
                throw new ValidationException("Los datos del pago no pueden ser nulos.");

            // Operación atómica: la lectura del saldo, su validación y la inserción del pago
            // corren dentro de UNA transacción compartida (ID-001), de modo que no puede quedar
            // un saldo negativo si la operación se interrumpe tras validar. La fecha la asigna
            // el servicio, no la UI (ID-011).
            await using var uow = _uowFactory.Create();
            await uow.BeginTransactionAsync();
            try
            {
                var presupuesto = await _presupuestoRepository.GetByIdAsync(dto.IdPresupuesto, uow.Context);
                if (presupuesto == null)
                    throw new NotFoundException($"El presupuesto ID {dto.IdPresupuesto} no existe o se encuentra inactivo.");

                decimal totalPagadoAnterior = await _pagoRepository.GetTotalPagadoByPresupuestoIdAsync(dto.IdPresupuesto, uow.Context);
                decimal saldoRestante = presupuesto.MontoTotal - totalPagadoAnterior;

                // ID-012: un pago mayor al saldo ya NO se rechaza; queda como saldo a favor del
                // cliente (se modela explicitamente en SaldoPresupuestoDto / CalculadoraSaldos).
                // La validación y la inserción siguen dentro de la misma transacción (ID-001).
                if (dto.MontoPagado < 0)
                    throw new BusinessException("El monto del pago no puede ser negativo.");

                var pago = new Pago
                {
                    IdPresupuesto = dto.IdPresupuesto,
                    MontoPagado = dto.MontoPagado,
                    FechaPago = DateTime.Now,
                    Modalidad = string.IsNullOrWhiteSpace(dto.Modalidad) ? "Efectivo" : dto.Modalidad.Trim(),
                    Activo = true
                };

                int id = await _pagoRepository.InsertAsync(pago, uow.Context);
                await uow.CommitAsync();
                return id > 0;
            }
            catch (AppException)
            {
                await uow.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                throw new BusinessException($"Error al registrar el pago del presupuesto ID {dto.IdPresupuesto}.", ex);
            }
        }

        public async Task<bool> AnularPagoAsync(int idPago)
        {
            if (idPago <= 0)
                throw new ValidationException("ID de pago inválido.");

            await using var uow = _uowFactory.Create();
            await uow.BeginTransactionAsync();
            try
            {
                int affected = await _pagoRepository.SoftDeleteAsync(idPago, uow.Context);
                if (affected > 0)
                {
                    await uow.CommitAsync();
                    return true;
                }

                await uow.RollbackAsync();
                throw new NotFoundException($"No se encontró el pago ID {idPago} para anular.");
            }
            catch (AppException)
            {
                await uow.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                throw new BusinessException($"Error al anular el pago ID {idPago}.", ex);
            }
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
                Modalidad = string.IsNullOrWhiteSpace(p.Modalidad) ? "Efectivo" : p.Modalidad,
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

        public async Task<IEnumerable<PagoDto>> GetByPresupuestoIdAsync(int presupuestoId)
        {
            if (presupuestoId <= 0)
                throw new ValidationException("ID de presupuesto inválido.");
            return await _pagoRepository.GetByPresupuestoIdAsync(presupuestoId);
        }
    }
}
