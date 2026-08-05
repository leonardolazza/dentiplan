using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Controllers;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Coordinadores
{
    /// <summary>
    /// Orquestación del grupo "Presupuestos": listado paginado, filtro en memoria (delegado a la vista),
    /// alertas del mes, alta unificada y paginación. NO toca controles; opera sobre IPresupuestoView.
    /// </summary>
    public class PresupuestoCoordinator
    {
        private readonly IPresupuestoController _presupuestoController;
        private readonly IPresupuestoView _view;

        private int _currentPage = 1;
        private int _pageSize = 10;
        private int _totalPages = 1;

        private List<PresupuestoDetalleDto> _ultimasAlertas = new();
        private bool _alertasDescartadas = false;

        public PresupuestoCoordinator(IPresupuestoController presupuestoController, IPresupuestoView view)
        {
            _presupuestoController = presupuestoController;
            _view = view;
        }

        public async Task CargarInicialAsync()
        {
            _view.CargarMesesAlta();
            _view.InicializarFechasAlta();
            _view.ConectarAutocompletadoTratamientos();
            await RefrescarTodoAsync();
            _view.MostrarLogo();
        }

        public async Task RefrescarTodoAsync()
        {
            await CargarListadoAsync();
            await CargarAlertasAsync();
        }

        public async Task CargarListadoAsync()
        {
            var result = await _presupuestoController.GetDetallesPagedAsync(_currentPage, _pageSize);
            if (result != null && result.Success && result.Data != null)
            {
                _totalPages = result.Data.TotalPages > 0 ? result.Data.TotalPages : 1;
                _view.MostrarListado(result.Data);
            }
            else if (result != null && !string.IsNullOrEmpty(result.Message))
            {
                _view.MostrarError($"Error al cargar listado: {result.Message}", "Error de Sistema");
            }
        }

        public async Task IrPaginaAnteriorAsync()
        {
            if (_currentPage > 1) { _currentPage--; await CargarListadoAsync(); }
        }

        public async Task IrPaginaSiguienteAsync()
        {
            if (_currentPage < _totalPages) { _currentPage++; await CargarListadoAsync(); }
        }

        public async Task CambiarTamanoPaginaAsync(int nuevoTamano)
        {
            if (nuevoTamano != _pageSize)
            {
                _pageSize = nuevoTamano;
                _currentPage = 1;
                await CargarListadoAsync();
            }
        }

        public async Task CargarAlertasAsync()
        {
            var result = await _presupuestoController.GetAlertasMesActualAsync();
            if (!result.Success || result.Data == null)
            {
                if (result != null && !string.IsNullOrEmpty(result.Message))
                    _view.MostrarError($"Error al cargar alertas de deudores: {result.Message}", "Error de Sistema");
                return;
            }

            _ultimasAlertas = result.Data
                .Where(a => a != null && a.SaldoRestante > 0.01m)
                .ToList()!;

            _view.MostrarAlertas(_ultimasAlertas, _alertasDescartadas);
        }

        public void VerAlertasSolicitado()
        {
            _alertasDescartadas = false;
            _view.MostrarAlertas(_ultimasAlertas, _alertasDescartadas);
        }

        public void AceptarAlertasSolicitado()
        {
            _alertasDescartadas = true;
            _view.MostrarAlertas(_ultimasAlertas, _alertasDescartadas);
        }

        public async Task GuardarUnificadoAsync()
        {
            var dto = _view.LeerDatosAlta();
            var result = await _presupuestoController.GuardarUnificadoAsync(dto);
            if (!result.Success)
            {
                string mensaje = result.Errors.Count > 0
                    ? string.Join("\n• ", result.Errors.Prepend(result.Message))
                    : result.Message;
                _view.MostrarAdvertencia(mensaje, "Validación");
                return;
            }

            _view.LimpiarAlta();
            await RefrescarTodoAsync();
            _view.MostrarInfo(result.Message, "Éxito de Registro");
        }
    }
}
