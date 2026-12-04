using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Exceptions;
using BudgetManager.Models.DTOs;
using BudgetManager.Services.Interfaces;

namespace BudgetManager.Controllers
{
    public class PagoController : IPagoController
    {
        private readonly IPagoService _pagoService;
        private readonly IValidator<CreatePagoDto> _createPagoValidator;

        public PagoController(
            IPagoService pagoService,
            IValidator<CreatePagoDto> createPagoValidator)
        {
            _pagoService = pagoService;
            _createPagoValidator = createPagoValidator;
        }

        public async Task<OperationResult<IEnumerable<PagoDto>>> GetAllActiveAsync()
        {
            try
            {
                var pagos = await _pagoService.GetAllActiveAsync();
                return OperationResult<IEnumerable<PagoDto>>.Ok(pagos);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<PagoDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<PagoDto>>.Fail($"Error al obtener pagos: {ex.Message}");
            }
        }

        public async Task<OperationResult<bool>> RegistrarPagoAsync(CreatePagoDto dto)
        {
            try
            {
                var validationResult = await _createPagoValidator.ValidateAsync(dto);
                if (!validationResult.IsValid)
                {
                    var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
                    return OperationResult<bool>.Fail("Validación fallida al registrar pago.", errors);
                }

                bool ok = await _pagoService.RegistrarPagoAsync(dto);
                if (ok) return OperationResult<bool>.Ok(true, "Pago registrado con éxito.");
                return OperationResult<bool>.Fail("No se pudo registrar el pago.");
            }
            catch (AppException appEx)
            {
                return OperationResult<bool>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al registrar el pago: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<ReporteIngresoDto>>> GetReporteIngresosAsync(int mes, int anio)
        {
            try
            {
                if (mes < 1 || mes > 12 || anio < 1)
                    return OperationResult<IEnumerable<ReporteIngresoDto>>.Fail("Mes o año fuera de rango.");

                var reporte = await _pagoService.GetReporteIngresosAsync(mes, anio);
                return OperationResult<IEnumerable<ReporteIngresoDto>>.Ok(reporte);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<ReporteIngresoDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<ReporteIngresoDto>>.Fail($"Error al generar el reporte de ingresos: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<IngresoMensualDto>>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta)
        {
            try
            {
                var serie = await _pagoService.GetIngresosPorMesAsync(desde, hasta);
                return OperationResult<IEnumerable<IngresoMensualDto>>.Ok(serie);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<IngresoMensualDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<IngresoMensualDto>>.Fail($"Error al obtener ingresos por mes: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<PagoDto>>> GetByClienteIdAsync(int clienteId)
        {
            try
            {
                if (clienteId <= 0)
                    return OperationResult<IEnumerable<PagoDto>>.Fail("ID de cliente inválido.");

                var pagos = await _pagoService.GetByClienteIdAsync(clienteId);
                return OperationResult<IEnumerable<PagoDto>>.Ok(pagos);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<PagoDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<PagoDto>>.Fail($"Error al obtener pagos del cliente: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<PagoDto>>> GetByPresupuestoIdAsync(int presupuestoId)
        {
            try
            {
                if (presupuestoId <= 0)
                    return OperationResult<IEnumerable<PagoDto>>.Fail("ID de presupuesto inválido.");

                var pagos = await _pagoService.GetByPresupuestoIdAsync(presupuestoId);
                return OperationResult<IEnumerable<PagoDto>>.Ok(pagos);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<PagoDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<PagoDto>>.Fail($"Error al obtener pagos del presupuesto: {ex.Message}");
            }
        }

        public async Task<OperationResult<bool>> AnularPagoAsync(int idPago)
        {
            try
            {
                if (idPago <= 0)
                    return OperationResult<bool>.Fail("ID de pago inválido.");

                bool ok = await _pagoService.AnularPagoAsync(idPago);
                if (ok) return OperationResult<bool>.Ok(true, "Pago anulado correctamente.");
                return OperationResult<bool>.Fail("No se pudo anular el pago.");
            }
            catch (AppException appEx)
            {
                return OperationResult<bool>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al anular pago: {ex.Message}");
            }
        }
    }
}
