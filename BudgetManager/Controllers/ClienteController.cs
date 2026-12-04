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
    public class ClienteController : IClienteController
    {
        private readonly IClienteService _clienteService;
        private readonly IValidator<CreateClienteDto> _createClienteValidator;
        private readonly IValidator<UpdateClienteDniDto> _updateDniValidator;

        public ClienteController(
            IClienteService clienteService,
            IValidator<CreateClienteDto> createClienteValidator,
            IValidator<UpdateClienteDniDto> updateDniValidator)
        {
            _clienteService = clienteService;
            _createClienteValidator = createClienteValidator;
            _updateDniValidator = updateDniValidator;
        }

        public async Task<OperationResult<ClienteDto?>> GetByIdAsync(int id)
        {
            try
            {
                if (id <= 0) return OperationResult<ClienteDto?>.Fail("ID de cliente inválido.");
                var result = await _clienteService.GetByIdAsync(id);
                if (result == null) return OperationResult<ClienteDto?>.Fail("Cliente no encontrado.");
                return OperationResult<ClienteDto?>.Ok(result);
            }
            catch (AppException appEx)
            {
                return OperationResult<ClienteDto?>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<ClienteDto?>.Fail($"Error al obtener cliente: {ex.Message}");
            }
        }

        public async Task<OperationResult<ClienteDto?>> GetByDniAsync(string dni)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dni))
                    return OperationResult<ClienteDto?>.Fail("DNI inválido.");
                var result = await _clienteService.GetByDniAsync(dni.Trim());
                if (result == null) return OperationResult<ClienteDto?>.Fail("Cliente no encontrado.");
                return OperationResult<ClienteDto?>.Ok(result);
            }
            catch (AppException appEx)
            {
                return OperationResult<ClienteDto?>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<ClienteDto?>.Fail($"Error al buscar cliente por DNI: {ex.Message}");
            }
        }

        public async Task<OperationResult<IEnumerable<ClienteDto>>> GetAllActiveAsync()
        {
            try
            {
                var result = await _clienteService.GetAllActiveAsync();
                return OperationResult<IEnumerable<ClienteDto>>.Ok(result);
            }
            catch (AppException appEx)
            {
                return OperationResult<IEnumerable<ClienteDto>>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<IEnumerable<ClienteDto>>.Fail($"Error al obtener clientes: {ex.Message}");
            }
        }

        public async Task<OperationResult<int>> CrearClienteAsync(CreateClienteDto dto)
        {
            try
            {
                var validationResult = await _createClienteValidator.ValidateAsync(dto);
                if (!validationResult.IsValid)
                {
                    var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
                    return OperationResult<int>.Fail("Validación fallida al crear el cliente.", errors);
                }

                int id = await _clienteService.GuardarClienteAsync(dto);
                return OperationResult<int>.Ok(id, "Cliente creado con éxito.");
            }
            catch (AppException appEx)
            {
                return OperationResult<int>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<int>.Fail($"Error al registrar el cliente: {ex.Message}");
            }
        }

        public async Task<OperationResult<int>> ModificarDniAsync(UpdateClienteDniDto dto)
        {
            try
            {
                var validationResult = await _updateDniValidator.ValidateAsync(dto);
                if (!validationResult.IsValid)
                {
                    var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
                    return OperationResult<int>.Fail("Validación fallida al actualizar DNI.", errors);
                }

                int rows = await _clienteService.ModificarDniClienteAsync(dto.IdCliente, dto.NuevoDni);
                return OperationResult<int>.Ok(rows, "DNI actualizado correctamente.");
            }
            catch (AppException appEx)
            {
                return OperationResult<int>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<int>.Fail($"Error al modificar el DNI: {ex.Message}");
            }
        }

        public async Task<OperationResult<bool>> EliminarClienteCascadaAsync(int idCliente)
        {
            try
            {
                if (idCliente <= 0) return OperationResult<bool>.Fail("ID de cliente inválido.");
                bool exito = await _clienteService.EliminarClienteCascadaAsync(idCliente);
                if (exito) return OperationResult<bool>.Ok(true, "Cliente eliminado correctamente.");
                return OperationResult<bool>.Fail("No se pudo eliminar el cliente o no existe.");
            }
            catch (AppException appEx)
            {
                return OperationResult<bool>.Fail(appEx.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<bool>.Fail($"Error al eliminar cliente: {ex.Message}");
            }
        }
    }
}
