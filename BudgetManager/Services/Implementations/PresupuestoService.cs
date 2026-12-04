using System;
using System.Threading.Tasks;
using BudgetManager.Exceptions;
using BudgetManager.Models.Entities;
using BudgetManager.Models.DTOs;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Services.Interfaces;

namespace BudgetManager.Services.Implementations
{
    /// <summary>
    /// Fachada que implementa IPresupuestoService. Conserva los comandos de escritura
    /// (con transacción vía IUnitOfWork) y delega las lecturas a PresupuestoQueryService
    /// y el cálculo de saldos a CalculadoraSaldos. El constructor público es idéntico al
    /// original para no alterar Program.cs ni el Controller.
    /// </summary>
    public class PresupuestoService : IPresupuestoService
    {
        private readonly IClienteRepository _clienteRepository;
        private readonly IPresupuestoRepository _presupuestoRepository;
        private readonly IPagoRepository _pagoRepository;
        private readonly ICuotaRepository _cuotaRepository;
        private readonly IUnitOfWorkFactory _uowFactory;
        private readonly PresupuestoQueryService _query;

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
            _query = new PresupuestoQueryService(presupuestoRepository, cuotaRepository);
        }

        // ---- Lecturas (delegadas a PresupuestoQueryService) ----

        public Task<PresupuestoDto?> GetByIdAsync(int id) => _query.GetByIdAsync(id);

        public Task<IEnumerable<CuotaDto>> ObtenerCuotasPorPresupuestoIdAsync(int presupuestoId)
            => _query.ObtenerCuotasPorPresupuestoIdAsync(presupuestoId);

        public Task<IEnumerable<PresupuestoDetalleDto>> GetListadoGeneralAsync()
            => _query.GetListadoGeneralAsync();

        public Task<PagedResult<PresupuestoDetalleDto>> GetDetallesPagedAsync(int pageNumber, int pageSize)
            => _query.GetDetallesPagedAsync(pageNumber, pageSize);

        public Task<IEnumerable<PresupuestoDetalleDto>> GetAlertasMesActualAsync()
            => _query.GetAlertasMesActualAsync();

        public Task<IEnumerable<PresupuestoDetalleDto>> GetByClienteIdAsync(int clienteId)
            => _presupuestoRepository.GetByClienteIdAsync(clienteId);

        // ---- Comandos (escritura con transacción) ----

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
                // 1. Reutilizar Cliente existente por DNI (si ya está activo) o insertar uno nuevo
                int clienteId;
                string dniTrim = dto.Cliente.Dni?.Trim() ?? string.Empty;
                Cliente? clienteExistente = !string.IsNullOrEmpty(dniTrim)
                    ? await _clienteRepository.GetByDniAsync(dniTrim, uow.Context)
                    : null;

                if (clienteExistente != null)
                {
                    clienteId = clienteExistente.Id;

                    bool cambiado = false;
                    if (!string.IsNullOrWhiteSpace(dto.Cliente.Nombre) && clienteExistente.Nombre != dto.Cliente.Nombre)
                    {
                        clienteExistente.Nombre = dto.Cliente.Nombre;
                        cambiado = true;
                    }
                    if (!string.IsNullOrWhiteSpace(dto.Cliente.Contacto) && clienteExistente.Contacto != dto.Cliente.Contacto)
                    {
                        clienteExistente.Contacto = dto.Cliente.Contacto;
                        cambiado = true;
                    }
                    if (cambiado)
                    {
                        await _clienteRepository.UpdateAsync(clienteExistente, uow.Context);
                    }
                }
                else
                {
                    var cliente = new Cliente
                    {
                        Nombre = dto.Cliente.Nombre,
                        Contacto = dto.Cliente.Contacto,
                        Dni = string.IsNullOrEmpty(dniTrim) ? dto.Cliente.Dni : dniTrim,
                        Activo = true
                    };
                    clienteId = await _clienteRepository.InsertAsync(cliente, uow.Context);
                    if (clienteId <= 0)
                    {
                        throw new BusinessException("No se pudo obtener el ID del cliente registrado.");
                    }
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
                    FechaCreacion = DateTime.Today,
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
                // 1. Modificar datos del cliente (Nombre, Contacto, DNI) si se proporcionaron
                bool actualizarCliente =
                    !string.IsNullOrWhiteSpace(dto.NuevoNombre) ||
                    !string.IsNullOrWhiteSpace(dto.NuevoContacto) ||
                    !string.IsNullOrWhiteSpace(dto.NuevoDni);

                if (actualizarCliente && dto.IdCliente > 0)
                {
                    var cliente = await _clienteRepository.GetByIdAsync(dto.IdCliente, uow.Context);
                    if (cliente != null)
                    {
                        bool cambiado = false;
                        if (!string.IsNullOrWhiteSpace(dto.NuevoNombre) && cliente.Nombre != dto.NuevoNombre)
                        {
                            cliente.Nombre = dto.NuevoNombre;
                            cambiado = true;
                        }
                        if (!string.IsNullOrWhiteSpace(dto.NuevoContacto) && cliente.Contacto != dto.NuevoContacto)
                        {
                            cliente.Contacto = dto.NuevoContacto;
                            cambiado = true;
                        }
                        if (!string.IsNullOrWhiteSpace(dto.NuevoDni) && cliente.Dni != dto.NuevoDni)
                        {
                            cliente.Dni = dto.NuevoDni;
                            cambiado = true;
                        }
                        if (cambiado)
                        {
                            await _clienteRepository.UpdateAsync(cliente, uow.Context);
                        }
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

        public async Task<SaldoPresupuestoDto> ObtenerSaldoRestanteAsync(int idPresupuesto)
        {
            if (idPresupuesto <= 0)
                throw new ValidationException("ID de presupuesto inválido.");

            var presupuesto = await _presupuestoRepository.GetByIdAsync(idPresupuesto);
            if (presupuesto == null)
                throw new NotFoundException($"El presupuesto ID {idPresupuesto} no existe.");

            decimal totalPagado = await _pagoRepository.GetTotalPagadoByPresupuestoIdAsync(idPresupuesto);
            return CalculadoraSaldos.CalcularSaldo(presupuesto.MontoTotal, totalPagado);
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
