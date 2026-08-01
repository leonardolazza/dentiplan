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
    public class PresupuestoService : IPresupuestoService
    {
        private readonly IClienteRepository _clienteRepository;
        private readonly IPresupuestoRepository _presupuestoRepository;
        private readonly IPagoRepository _pagoRepository;
        private readonly ICuotaRepository _cuotaRepository;
        private readonly IUnitOfWorkFactory _uowFactory;

        public PresupuestoService(
            IClienteRepository clienteRepository,
            IPresupuestoRepository presupuestoRepository,
            IPagoRepository pagoRepository,
            ICuotaRepository cuotaRepository,
            IUnitOfWorkFactory uowFactory)
        {
            _clienteRepository = clienteRepository;
            _presupuestoRepository = presupuestoRepository;
            _pagoRepository = pagoRepository;
            _cuotaRepository = cuotaRepository;
            _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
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

        public async Task<int> GuardarPresupuestoAsync(CreatePresupuestoDto dto)
        {
            if (dto == null)
                throw new ValidationException("El presupuesto a guardar no puede ser nulo.");

            var presupuesto = new Presupuesto
            {
                IdCliente = dto.IdCliente,
                Descripcion = dto.Descripcion,
                MontoTotal = dto.MontoTotal,
                MesAviso = dto.MesAviso,
                Tratamiento = dto.Tratamiento,
                Estado = dto.Estado,
                Doctor = dto.Doctor,
                ValidezDias = dto.ValidezDias,
                Activo = true
            };

            return await _presupuestoRepository.InsertAsync(presupuesto);
        }

        public async Task<int> GuardarUnificadoAsync(CreatePresupuestoUnificadoDto dto)
        {
            if (dto == null)
                throw new ValidationException("Los datos unificados no pueden ser nulos.");

            await using var uow = _uowFactory.Create();
            await uow.BeginTransactionAsync();
            try
            {
                // 1. Insertar Cliente
                var cliente = new Cliente
                {
                    Nombre = dto.Cliente.Nombre,
                    Contacto = dto.Cliente.Contacto,
                    Dni = dto.Cliente.Dni,
                    Activo = true
                };
                int clienteId = await _clienteRepository.InsertAsync(cliente, uow.Context);
                if (clienteId <= 0)
                {
                    throw new BusinessException("No se pudo obtener el ID del cliente registrado.");
                }

                // 2. Insertar Presupuesto
                var presupuesto = new Presupuesto
                {
                    IdCliente = clienteId,
                    Descripcion = dto.Presupuesto.Descripcion,
                    MontoTotal = dto.Presupuesto.MontoTotal,
                    MesAviso = dto.Presupuesto.MesAviso,
                    Tratamiento = dto.Presupuesto.Tratamiento,
                    Estado = dto.Presupuesto.Estado,
                    Doctor = dto.Presupuesto.Doctor,
                    ValidezDias = dto.Presupuesto.ValidezDias,
                    Activo = true
                };
                int presupuestoId = await _presupuestoRepository.InsertAsync(presupuesto, uow.Context);
                if (presupuestoId <= 0)
                {
                    throw new BusinessException("No se pudo obtener el ID del presupuesto registrado.");
                }

                // 3. Insertar las cuotas asociadas al presupuesto
                if (dto.Cuotas != null)
                {
                    foreach (var cuotaDto in dto.Cuotas)
                    {
                        var cuota = new Cuota
                        {
                            IdPresupuesto = presupuestoId,
                            Concepto = cuotaDto.Concepto,
                            FechaLimite = cuotaDto.FechaLimite,
                            Monto = cuotaDto.Monto,
                            Modalidad = string.IsNullOrEmpty(cuotaDto.Modalidad) ? "Efectivo" : cuotaDto.Modalidad,
                            Activo = true
                        };
                        await _cuotaRepository.InsertAsync(cuota, uow.Context);
                    }
                }

                await uow.CommitAsync();
                return presupuestoId;
            }
            catch (AppException)
            {
                await uow.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                throw new BusinessException("Ocurrió un error inesperado al procesar el guardado unificado.", ex);
            }
        }

        public async Task<bool> ActualizarPresupuestoAsync(UpdatePresupuestoDto dto)
        {
            if (dto == null || dto.Id <= 0)
                throw new ValidationException("Datos de actualización de presupuesto inválidos.");

            await using var uow = _uowFactory.Create();
            await uow.BeginTransactionAsync();
            try
            {
                // 1. Modificar DNI del cliente si se proporcionó
                if (!string.IsNullOrWhiteSpace(dto.NuevoDni) && dto.IdCliente > 0)
                {
                    var cliente = await _clienteRepository.GetByIdAsync(dto.IdCliente, uow.Context);
                    if (cliente != null && cliente.Dni != dto.NuevoDni)
                    {
                        cliente.Dni = dto.NuevoDni;
                        await _clienteRepository.UpdateAsync(cliente, uow.Context);
                    }
                }

                // 2. Actualizar el presupuesto
                var presupuesto = new Presupuesto
                {
                    Id = dto.Id,
                    IdCliente = dto.IdCliente,
                    Descripcion = dto.Descripcion,
                    MontoTotal = dto.MontoTotal,
                    MesAviso = dto.MesAviso,
                    Tratamiento = dto.Tratamiento,
                    Estado = dto.Estado,
                    Doctor = dto.Doctor,
                    ValidezDias = dto.ValidezDias,
                    Activo = true
                };
                await _presupuestoRepository.UpdateAsync(presupuesto, uow.Context);

                // 3. Desactivar cuotas previas
                await _cuotaRepository.SoftDeleteByPresupuestoIdAsync(dto.Id, uow.Context);

                // 4. Insertar las cuotas actualizadas
                if (dto.Cuotas != null)
                {
                    foreach (var cuotaDto in dto.Cuotas)
                    {
                        var cuota = new Cuota
                        {
                            IdPresupuesto = dto.Id,
                            Concepto = cuotaDto.Concepto,
                            FechaLimite = cuotaDto.FechaLimite,
                            Monto = cuotaDto.Monto,
                            Modalidad = string.IsNullOrEmpty(cuotaDto.Modalidad) ? "Efectivo" : cuotaDto.Modalidad,
                            Activo = true
                        };
                        await _cuotaRepository.InsertAsync(cuota, uow.Context);
                    }
                }

                await uow.CommitAsync();
                return true;
            }
            catch (AppException)
            {
                await uow.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                throw new BusinessException($"Error al actualizar el presupuesto ID {dto.Id}.", ex);
            }
        }

        public async Task<decimal> ObtenerSaldoRestanteAsync(int idPresupuesto)
        {
            if (idPresupuesto <= 0)
                throw new ValidationException("ID de presupuesto inválido.");

            var presupuesto = await _presupuestoRepository.GetByIdAsync(idPresupuesto);
            if (presupuesto == null)
                throw new NotFoundException($"El presupuesto ID {idPresupuesto} no existe.");

            decimal totalPagado = await _pagoRepository.GetTotalPagadoByPresupuestoIdAsync(idPresupuesto);
            return presupuesto.MontoTotal - totalPagado;
        }

        public async Task<bool> EliminarPresupuestoAsync(int idPresupuesto)
        {
            if (idPresupuesto <= 0)
                throw new ValidationException("ID de presupuesto inválido.");

            await using var uow = _uowFactory.Create();
            await uow.BeginTransactionAsync();
            try
            {
                int affectedRows = await _presupuestoRepository.SoftDeleteAsync(idPresupuesto, uow.Context);

                if (affectedRows > 0)
                {
                    await uow.CommitAsync();
                    return true;
                }
                else
                {
                    await uow.RollbackAsync();
                    throw new NotFoundException($"No se encontró el presupuesto ID {idPresupuesto} para desactivar.");
                }
            }
            catch (AppException)
            {
                await uow.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                throw new BusinessException($"Error al eliminar presupuesto {idPresupuesto}.", ex);
            }
        }
    }
}
