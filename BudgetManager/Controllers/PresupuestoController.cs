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
    public class PresupuestoController : IPresupuestoController
    {
        private readonly IPresupuestoService _presupuestoService;
        private readonly IValidator<CreatePresupuestoDto> _createPresupuestoValidator;
        private readonly IValidator<UpdatePresupuestoDto> _updatePresupuestoValidator;
        private readonly IValidator<CreatePresupuestoUnificadoDto> _createUnificadoValidator;

        public PresupuestoController(
            IPresupuestoService presupuestoService,
            IValidator<CreatePresupuestoDto> createPresupuestoValidator,
            IValidator<UpdatePresupuestoDto> updatePresupuestoValidator,
            IValidator<CreatePresupuestoUnificadoDto> createUnificadoValidator)
        {
            _presupuestoService = presupuestoService;
            _createPresupuestoValidator = createPresupuestoValidator;
            _updatePresupuestoValidator = updatePresupuestoValidator;
            _createUnificadoValidator = createUnificadoValidator;
        }

        public async Task<OperationResult<PresupuestoDto?>> GetByIdAsync(int id)
        {
            try
            {
                if (id <= 0) return OperationResult<PresupuestoDto?>.Fail("ID de presupuesto inválido.");
                var result = await _presupuestoService.GetByIdAsync(id);
                if (result == null) return OperationResult<PresupuestoDto?>.Fail("Presupuesto no encontrado.");
                return OperationResult<PresupuestoDto?>.Ok(result);
            }
            catch (AppException appEx)
            {
                return OperationResult<PresupuestoDto?>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<PresupuestoDto?>.Fail($"Error al obtener presupuesto: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<PresupuestoDetalleDto>>> GetListadoGeneralAsync()
        {
            try
            {
                var list = await _presupuestoService.GetListadoGeneralAsync();
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Ok(list);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Fail($"Error al cargar el listado de presupuestos: {ex.Message}");
            }
        }

        public async Task<OperationResult<PagedResult<PresupuestoDetalleDto>>> GetDetallesPagedAsync(int pageNumber, int pageSize)
        {
            try
            {
                if (pageNumber < 1) pageNumber = 1;
                if (pageSize < 1) pageSize = 10;
                var paged = await _presupuestoService.GetDetallesPagedAsync(pageNumber, pageSize);
                return OperationResult<PagedResult<PresupuestoDetalleDto>>.Ok(paged);
            }
            catch (AppException appEx)
            {
                return OperationResult<PagedResult<PresupuestoDetalleDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<PagedResult<PresupuestoDetalleDto>>.Fail($"Error al cargar el listado paginado: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<PresupuestoDetalleDto>>> GetAlertasMesActualAsync()
        {
            try
            {
                var list = await _presupuestoService.GetAlertasMesActualAsync();
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Ok(list);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Fail($"Error al cargar alertas del mes: {ex.Message}");
            }
        }

        public async Task<OperationResult<int>> GuardarUnificadoAsync(CreatePresupuestoUnificadoDto dto)
        {
            try
            {
                var validationResult = await _createUnificadoValidator.ValidateAsync(dto);
                if (!validationResult.IsValid)
                {
                    var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
                    return OperationResult<int>.Fail("Validación fallida al registrar cliente y presupuesto.", errors);
                }

                int id = await _presupuestoService.GuardarUnificadoAsync(dto);
                return OperationResult<int>.Ok(id, "Cliente, Presupuesto y Plan de Pagos registrados con éxito.");
            }
            catch (AppException appEx)
            {
                return OperationResult<int>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<int>.Fail($"Error al procesar el guardado transaccional: {ex.Message}");
            }
        }

        public async Task<OperationResult<bool>> ActualizarUnificadoAsync(UpdatePresupuestoDto dto)
        {
            try
            {
                var validationResult = await _updatePresupuestoValidator.ValidateAsync(dto);
                if (!validationResult.IsValid)
                {
                    var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
                    return OperationResult<bool>.Fail("Validación fallida al actualizar presupuesto.", errors);
                }

                bool res = await _presupuestoService.ActualizarPresupuestoAsync(dto);
                if (res) return OperationResult<bool>.Ok(true, "Presupuesto y Plan de Pagos modificados con éxito.");
                return OperationResult<bool>.Fail("No se pudo actualizar el presupuesto.");
            }
            catch (AppException appEx)
            {
                return OperationResult<bool>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al guardar cambios: {ex.Message}");
            }
        }

        public async Task<OperationResult<decimal>> ObtenerSaldoRestanteAsync(int idPresupuesto)
        {
            try
            {
                if (idPresupuesto <= 0) return OperationResult<decimal>.Fail("ID inválido.");
                decimal saldo = await _presupuestoService.ObtenerSaldoRestanteAsync(idPresupuesto);
                return OperationResult<decimal>.Ok(saldo);
            }
            catch (AppException appEx)
            {
                return OperationResult<decimal>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<decimal>.Fail($"Error al obtener saldo restante: {ex.Message}");
            }
        }

        public async Task<OperationResult<bool>> EliminarPresupuestoAsync(int idPresupuesto)
        {
            try
            {
                if (idPresupuesto <= 0) return OperationResult<bool>.Fail("ID inválido.");
                bool ok = await _presupuestoService.EliminarPresupuestoAsync(idPresupuesto);
                if (ok) return OperationResult<bool>.Ok(true, "Presupuesto desactivado exitosamente.");
                return OperationResult<bool>.Fail("No se pudo desactivar el presupuesto.");
            }
            catch (AppException appEx)
            {
                return OperationResult<bool>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al eliminar presupuesto: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<CuotaDto>>> ObtenerCuotasPorPresupuestoIdAsync(int presupuestoId)
        {
            try
            {
                if (presupuestoId <= 0) return OperationResult<IEnumerable<CuotaDto>>.Fail("ID inválido.");
                var cuotas = await _presupuestoService.ObtenerCuotasPorPresupuestoIdAsync(presupuestoId);
                return OperationResult<IEnumerable<CuotaDto>>.Ok(cuotas);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<CuotaDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<CuotaDto>>.Fail($"Error al obtener cuotas: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<PresupuestoDetalleDto>>> GetByClienteIdAsync(int clienteId)
        {
            try
            {
                if (clienteId <= 0) return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Fail("ID de cliente inválido.");
                var list = await _presupuestoService.GetByClienteIdAsync(clienteId);
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Ok(list);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<PresupuestoDetalleDto>>.Fail($"Error al obtener presupuestos del cliente: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<CuotaPorVencerDto>>> GetCuotasPorVencerAsync(DateTime desde, DateTime hasta)
        {
            try
            {
                if (desde > hasta) return OperationResult<IEnumerable<CuotaPorVencerDto>>.Fail("La fecha 'desde' no puede ser mayor que 'hasta'.");
                var list = await _presupuestoService.GetCuotasPorVencerAsync(desde, hasta);
                return OperationResult<IEnumerable<CuotaPorVencerDto>>.Ok(list);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<CuotaPorVencerDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<CuotaPorVencerDto>>.Fail($"Error al obtener cuotas por vencer: {ex.Message}");
            }
        }
    }
}
