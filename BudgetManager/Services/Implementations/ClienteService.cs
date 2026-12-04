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
    public class ClienteService : IClienteService
    {
        private readonly IClienteRepository _clienteRepository;
        private readonly IUnitOfWorkFactory _uowFactory;

        public ClienteService(
            IClienteRepository clienteRepository,
            IUnitOfWorkFactory uowFactory)
        {
            _clienteRepository = clienteRepository;
            _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
        }

        public ClienteService(
            IClienteRepository clienteRepository,
            IPresupuestoRepository presupuestoRepository,
            IPagoRepository pagoRepository,
            IAnotacionRepository anotacionRepository,
            ICuotaRepository cuotaRepository,
            IUnitOfWorkFactory uowFactory)
            : this(clienteRepository, uowFactory)
        {
        }

        public async Task<ClienteDto?> GetByIdAsync(int id)
        {
            if (id <= 0)
                throw new ValidationException("El ID del cliente debe ser mayor a cero.");

            var cliente = await _clienteRepository.GetByIdAsync(id);
            if (cliente == null) return null;

            return new ClienteDto
            {
                Id = cliente.Id,
                Nombre = cliente.Nombre,
                Contacto = cliente.Contacto,
                Dni = cliente.Dni,
                Activo = cliente.Activo
            };
        }

        public async Task<ClienteDto?> GetByDniAsync(string dni)
        {
            if (string.IsNullOrWhiteSpace(dni))
                return null;

            var cliente = await _clienteRepository.GetByDniAsync(dni.Trim());
            if (cliente == null) return null;

            return new ClienteDto
            {
                Id = cliente.Id,
                Nombre = cliente.Nombre,
                Contacto = cliente.Contacto,
                Dni = cliente.Dni,
                Activo = cliente.Activo
            };
        }

        public async Task<IEnumerable<ClienteDto>> GetAllActiveAsync()
        {
            var clientes = await _clienteRepository.GetAllActiveAsync();
            return clientes.Select(c => new ClienteDto
            {
                Id = c.Id,
                Nombre = c.Nombre,
                Contacto = c.Contacto,
                Dni = c.Dni,
                Activo = c.Activo
            });
        }

        public async Task<int> GuardarClienteAsync(CreateClienteDto dto)
        {
            if (dto == null)
                throw new ValidationException("Los datos del cliente no pueden ser nulos.");

            var cliente = new Cliente
            {
                Nombre = dto.Nombre,
                Contacto = dto.Contacto,
                Dni = dto.Dni,
                Activo = true
            };

            return await _clienteRepository.InsertAsync(cliente);
        }

        public async Task<int> ModificarDniClienteAsync(int idCliente, string nuevoDni)
        {
            if (idCliente <= 0)
                throw new ValidationException("ID de cliente inválido.");

            var cliente = await _clienteRepository.GetByIdAsync(idCliente);
            if (cliente == null)
                throw new NotFoundException($"El cliente con ID {idCliente} no existe o se encuentra inactivo.");

            cliente.Dni = nuevoDni;
            return await _clienteRepository.UpdateAsync(cliente);
        }

        public async Task<bool> EliminarClienteCascadaAsync(int idCliente)
        {
            if (idCliente <= 0)
                throw new ValidationException("ID de cliente inválido.");

            await using var uow = _uowFactory.Create();
            await uow.BeginTransactionAsync();
            try
            {
                int affectedRows = await _clienteRepository.SoftDeleteAsync(idCliente, uow.Context);

                if (affectedRows > 0)
                {
                    await uow.CommitAsync();
                    return true;
                }

                await uow.RollbackAsync();
                throw new NotFoundException($"No se encontró el cliente con ID {idCliente} para eliminar.");
            }
            catch (AppException)
            {
                await uow.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                throw new BusinessException($"Error al procesar el borrado en cascada del cliente {idCliente}.", ex);
            }
        }
    }
}
