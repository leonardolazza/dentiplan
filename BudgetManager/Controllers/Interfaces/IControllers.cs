using System.Collections.Generic;
using System.Threading.Tasks;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Controllers.Interfaces
{
    /// <summary>
    /// Abstracción de PresupuestoController para permitir testear los coordinadores con stubs.
    /// </summary>
    public interface IPresupuestoController
    {
        Task<OperationResult<PagedResult<PresupuestoDetalleDto>>> GetDetallesPagedAsync(int pageNumber, int pageSize);
        Task<OperationResult<IEnumerable<PresupuestoDetalleDto>>> GetAlertasMesActualAsync();
        Task<OperationResult<int>> GuardarUnificadoAsync(CreatePresupuestoUnificadoDto dto);
        Task<OperationResult<PresupuestoDto?>> GetByIdAsync(int id);
        Task<OperationResult<IEnumerable<CuotaDto>>> ObtenerCuotasPorPresupuestoIdAsync(int presupuestoId);
        Task<OperationResult<decimal>> ObtenerSaldoRestanteAsync(int idPresupuesto);
        Task<OperationResult<bool>> ActualizarUnificadoAsync(UpdatePresupuestoDto dto);
        Task<OperationResult<IEnumerable<PresupuestoDetalleDto>>> GetByClienteIdAsync(int clienteId);
        Task<OperationResult<IEnumerable<CuotaPorVencerDto>>> GetCuotasPorVencerAsync(DateTime desde, DateTime hasta);
    }

    public interface IClienteController
    {
        Task<OperationResult<ClienteDto?>> GetByIdAsync(int id);
        Task<OperationResult<bool>> EliminarClienteCascadaAsync(int idCliente);
    }

    public interface IPagoController
    {
        Task<OperationResult<bool>> RegistrarPagoAsync(CreatePagoDto dto);
        Task<OperationResult<IEnumerable<ReporteIngresoDto>>> GetReporteIngresosAsync(int mes, int anio);
        Task<OperationResult<IEnumerable<IngresoMensualDto>>> GetIngresosPorMesAsync(DateTime desde, DateTime hasta);
        Task<OperationResult<IEnumerable<PagoDto>>> GetByClienteIdAsync(int clienteId);
    }

    public interface IAnotacionController
    {
        Task<OperationResult<IEnumerable<AnotacionDto>>> GetByClienteIdAsync(int clienteId);
        Task<OperationResult<int>> AgregarAnotacionAsync(CreateAnotacionDto dto);
    }
}
