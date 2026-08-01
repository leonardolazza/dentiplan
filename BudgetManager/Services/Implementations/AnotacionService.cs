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
    public class AnotacionService : IAnotacionService
    {
        private readonly IAnotacionRepository _anotacionRepository;
        private readonly IClienteRepository _clienteRepository;

        public AnotacionService(
            IAnotacionRepository anotacionRepository,
            IClienteRepository clienteRepository)
        {
            _anotacionRepository = anotacionRepository;
            _clienteRepository = clienteRepository;
        }

        public async Task<IEnumerable<AnotacionDto>> GetByClienteIdAsync(int clienteId)
        {
            if (clienteId <= 0) return Array.Empty<AnotacionDto>();
            
            var notes = await _anotacionRepository.GetByClienteIdAsync(clienteId);
            return notes.Select(n => new AnotacionDto
            {
                Id = n.Id,
                IdCliente = n.IdCliente,
                Texto = n.Texto,
                FechaRegistro = n.FechaRegistro,
                Activo = n.Activo
            });
        }

        public async Task<int> AgregarAnotacionAsync(CreateAnotacionDto dto)
        {
            if (dto == null)
                throw new ValidationException("Los datos de la anotación no pueden ser nulos.");

            var cliente = await _clienteRepository.GetByIdAsync(dto.IdCliente);
            if (cliente == null)
                throw new NotFoundException($"El cliente ID {dto.IdCliente} no existe o está inactivo.");

            var anotacion = new Anotacion
            {
                IdCliente = dto.IdCliente,
                Texto = dto.Texto,
                FechaRegistro = dto.FechaRegistro,
                Activo = true
            };

            return await _anotacionRepository.InsertAsync(anotacion);
        }
    }
}
