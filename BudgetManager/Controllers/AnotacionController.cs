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
    public class AnotacionController : IAnotacionController
    {
        private readonly IAnotacionService _anotacionService;
        private readonly IValidator<CreateAnotacionDto> _createAnotacionValidator;
        private readonly IValidator<UpdateAnotacionDto> _updateAnotacionValidator;

        public AnotacionController(
            IAnotacionService anotacionService,
            IValidator<CreateAnotacionDto> createAnotacionValidator,
            IValidator<UpdateAnotacionDto>? updateAnotacionValidator = null)
        {
            _anotacionService = anotacionService;
            _createAnotacionValidator = createAnotacionValidator;
            _updateAnotacionValidator = updateAnotacionValidator ?? new Models.Validators.UpdateAnotacionDtoValidator();
        }

        public async Task<OperationResult<bool>> EditarAnotacionAsync(UpdateAnotacionDto dto)
        {
            try
            {
                var validationResult = await _updateAnotacionValidator.ValidateAsync(dto);
                if (!validationResult.IsValid)
                {
                    var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
                    return OperationResult<bool>.Fail("Validación fallida al editar la anotación.", errors);
                }

                await _anotacionService.EditarAnotacionAsync(dto);
                return OperationResult<bool>.Ok(true, "Anotación actualizada.");
            }
            catch (AppException appEx)
            {
                return OperationResult<bool>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al editar la anotación: {ex.Message}");
            }
        }

        public async Task<OperationResult<bool>> EliminarAnotacionAsync(int id)
        {
            try
            {
                if (id <= 0) return OperationResult<bool>.Fail("ID de anotación inválido.");
                await _anotacionService.EliminarAnotacionAsync(id);
                return OperationResult<bool>.Ok(true, "Anotación borrada.");
            }
            catch (AppException appEx)
            {
                return OperationResult<bool>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al borrar la anotación: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<AnotacionDto>>> GetByClienteIdAsync(int clienteId)
        {
            try
            {
                if (clienteId <= 0) return OperationResult<IEnumerable<AnotacionDto>>.Fail("ID de cliente inválido.");
                var notes = await _anotacionService.GetByClienteIdAsync(clienteId);
                return OperationResult<IEnumerable<AnotacionDto>>.Ok(notes);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<AnotacionDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<AnotacionDto>>.Fail($"Error al obtener anotaciones: {ex.Message}");
            }
        }

        public async Task<OperationResult<int>> AgregarAnotacionAsync(CreateAnotacionDto dto)
        {
            try
            {
                var validationResult = await _createAnotacionValidator.ValidateAsync(dto);
                if (!validationResult.IsValid)
                {
                    var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
                    return OperationResult<int>.Fail("Validación fallida al agregar anotación.", errors);
                }

                int id = await _anotacionService.AgregarAnotacionAsync(dto);
                return OperationResult<int>.Ok(id, "Anotación guardada en el historial.");
            }
            catch (AppException appEx)
            {
                return OperationResult<int>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<int>.Fail($"Error al agregar anotación: {ex.Message}");
            }
        }
    }
}
