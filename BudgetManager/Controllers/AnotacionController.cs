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

        public AnotacionController(
            IAnotacionService anotacionService,
            IValidator<CreateAnotacionDto> createAnotacionValidator)
        {
            _anotacionService = anotacionService;
            _createAnotacionValidator = createAnotacionValidator;
        }

        public async Task<OperationResult<IEnumerable<AnotacionDto>>> GetByClienteIdAsync(int clienteId)
        {
            try
            {
                if (clienteId <= 0) return OperationResult<IEnumerable<AnotacionDto>>.Ok(Array.Empty<AnotacionDto>());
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
