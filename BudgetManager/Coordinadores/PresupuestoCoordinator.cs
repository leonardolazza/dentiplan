using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BudgetManager.Controllers;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Helpers;
using BudgetManager.Models.DTOs;
using BudgetManager.Services;

namespace BudgetManager.Coordinadores
{
    /// <summary>
    /// Criterio de ordenamiento del listado general de presupuestos/clientes.
    /// </summary>
    public enum OrdenClientes
    {
        /// <summary>Más recientes primero (ID descendente, orden por defecto).</summary>
        Recientes = 0,
        /// <summary>Orden alfabético por nombre de cliente (A → Z).</summary>
        AlfabeticoAsc = 1,
        /// <summary>Orden alfabético inverso por nombre de cliente (Z → A).</summary>
        AlfabeticoDesc = 2
    }

    /// <summary>
    /// Orquestación del grupo "Presupuestos": listado paginado, filtro global sobre todos los pacientes,
    /// alertas del mes, alta unificada y paginación. NO toca controles; opera sobre IPresupuestoView.
    /// </summary>
    public class PresupuestoCoordinator
    {
        private readonly IPresupuestoController _presupuestoController;
        private readonly IClienteController? _clienteController;
        private readonly IPagoController? _pagoController;
        private readonly IPresupuestoView _view;

        private int _currentPage = 1;
        private int _pageSize = 10;
        private int _totalPages = 1;

        private string _searchText = string.Empty;
        private string _searchDni = string.Empty;
        private OrdenClientes _ordenActual = OrdenClientes.Recientes;
        private List<PresupuestoDetalleDto> _todosLosPresupuestos = new();

        private List<GrupoDeudorMes> _ultimosGrupos = new();

        /// <summary>
        /// El detalle de deudores arranca plegado: se ve solo la franja de una línea con el total
        /// atrasado, y el detalle se abre a pedido (antes ocupaba media pantalla al abrir la app).
        /// </summary>
        private bool _alertasDescartadas = true;

        private FiltroRapido _filtroRapido = FiltroRapido.Ninguno;

        /// <summary>Filtro rápido activo (el de la tarjeta tocada), o Ninguno.</summary>
        public FiltroRapido FiltroRapidoActual => _filtroRapido;

        public PresupuestoCoordinator(
            IPresupuestoController presupuestoController,
            IPresupuestoView view,
            IClienteController? clienteController = null,
            IPagoController? pagoController = null)
        {
            _presupuestoController = presupuestoController;
            _view = view;
            _clienteController = clienteController;
            _pagoController = pagoController;
        }

        /// <summary>
        /// Busca si el DNI ingresado en el alta pertenece a un paciente existente y
        /// autocompleta Nombre y Contacto en la vista para reutilizar su ficha.
        /// </summary>
        public async Task BuscarClienteExistentePorDniAsync(string? dni)
        {
            string limpio = dni?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(limpio) || _clienteController == null)
            {
                _view.AutocompletarClienteExistente(null);
                return;
            }

            var res = await _clienteController.GetByDniAsync(limpio);
            if (res != null && res.Success && res.Data != null)
            {
                _view.AutocompletarClienteExistente(res.Data);
            }
            else
            {
                _view.AutocompletarClienteExistente(null);
            }
        }

        public async Task CargarInicialAsync()
        {
            _view.CargarMesesAlta();
            _view.InicializarFechasAlta();
            _view.ConectarAutocompletadoTratamientos();
            await RefrescarTodoAsync();
        }

        public async Task RefrescarTodoAsync()
        {
            var result = await _presupuestoController.GetListadoGeneralAsync();
            if (result != null && result.Success && result.Data != null)
            {
                _todosLosPresupuestos = result.Data.ToList();
                MostrarPaginaFiltrada();
                ActualizarAlertasDesdeListado(_todosLosPresupuestos);
                await ActualizarResumenDashboardAsync(_todosLosPresupuestos);
            }
            else if (result != null && !string.IsNullOrEmpty(result.Message))
            {
                _view.MostrarError($"Error al cargar listado: {result.Message}", "Error de Sistema");
            }
        }

        private async Task ActualizarResumenDashboardAsync(IReadOnlyCollection<PresupuestoDetalleDto> listado)
        {
            decimal cobradoMes = 0m;
            if (_pagoController != null)
            {
                var hoy = DateTime.Now;
                var rep = await _pagoController.GetReporteIngresosAsync(hoy.Month, hoy.Year);
                if (rep != null && rep.Success && rep.Data != null)
                    cobradoMes = rep.Data.Sum(r => r.MontoPagado);
            }

            var hoyFecha = DateTime.Today;
            var resumen = CalcularResumenDashboard(listado, cobradoMes, hoyFecha);

            // Ingresos de los últimos 6 meses: comparación con el mes anterior y la barrita.
            if (_pagoController != null)
            {
                var inicioMes = new DateTime(hoyFecha.Year, hoyFecha.Month, 1);
                var desde = inicioMes.AddMonths(-5);
                var hasta = inicioMes.AddMonths(1).AddDays(-1);
                var ing = await _pagoController.GetIngresosPorMesAsync(desde, hasta);
                var datos = (ing != null && ing.Success && ing.Data != null) ? ing.Data.ToList() : new List<IngresoMensualDto>();
                resumen.UltimosMeses = ArmarUltimosMeses(datos, inicioMes, 6);
                resumen.CobradoMesAnterior = resumen.UltimosMeses[^2].Total;
            }
            resumen.NombreMesAnterior = CulturaEsAr.DateTimeFormat.GetMonthName(hoyFecha.AddMonths(-1).Month);

            _view.MostrarResumenDashboard(resumen);
        }

        private static readonly System.Globalization.CultureInfo CulturaEsAr = new("es-AR");

        /// <summary>
        /// Arma exactamente <paramref name="cantidad"/> meses terminando en el mes actual, con 0 en
        /// los meses sin ingresos (la consulta solo devuelve meses con pagos).
        /// </summary>
        public static List<IngresoMensualDto> ArmarUltimosMeses(IEnumerable<IngresoMensualDto> datos, DateTime inicioMesActual, int cantidad)
        {
            var lista = new List<IngresoMensualDto>();
            for (int i = cantidad - 1; i >= 0; i--)
            {
                var m = inicioMesActual.AddMonths(-i);
                decimal total = datos.Where(d => d.Anio == m.Year && d.Mes == m.Month).Sum(d => d.Total);
                lista.Add(new IngresoMensualDto { Anio = m.Year, Mes = m.Month, Total = total });
            }
            return lista;
        }

        /// <summary>
        /// Calcula las métricas KPI del dashboard principal a partir del listado activo y lo cobrado en el mes.
        /// </summary>
        public static ResumenDashboardDto CalcularResumenDashboard(
            IEnumerable<PresupuestoDetalleDto>? listado,
            decimal cobradoMesActual,
            DateTime? hoy = null)
        {
            var dia = (hoy ?? DateTime.Today).Date;
            var items = (listado ?? Array.Empty<PresupuestoDetalleDto>()).ToList();
            decimal saldoPendiente = 0m;
            int saldados = 0;
            int vencidos = 0;
            int conSaldo = 0;
            decimal montoAtrasado = 0m;
            int cuotasVencidas = 0;
            int cuotasSemana = 0;
            decimal montoSemana = 0m;
            var pacientesAtrasados = new HashSet<int>();

            foreach (var p in items)
            {
                var saldo = Services.Implementations.CalculadoraSaldos.CalcularSaldo(p.MontoTotal, p.TotalPagado);
                saldoPendiente += saldo.SaldoPendiente;
                if (saldo.SaldoPendiente > 0.01m)
                    conSaldo++;
                if (saldo.SaldoPendiente <= 0.01m && p.MontoTotal > 0m)
                    saldados++;
                if (p.EstaVencido)
                    vencidos++;

                decimal atrasado = PanelDelDia.MontoAtrasado(p, dia);
                if (atrasado > 0.01m)
                {
                    montoAtrasado += atrasado;
                    pacientesAtrasados.Add(p.IdCliente);
                }
                cuotasVencidas += PanelDelDia.CuotasImpagas(p).Count(c => c.fecha < dia);
                foreach (var c in PanelDelDia.CuotasDeLaSemana(p, dia))
                {
                    cuotasSemana++;
                    montoSemana += c.faltante;
                }
            }

            return new ResumenDashboardDto
            {
                CobradoMesActual = cobradoMesActual,
                SaldoPendienteTotal = saldoPendiente,
                PresupuestosActivos = items.Count,
                PresupuestosSaldados = saldados,
                PresupuestosVencidos = vencidos,
                PresupuestosConSaldo = conSaldo,
                PacientesAtrasados = pacientesAtrasados.Count,
                MontoAtrasado = montoAtrasado,
                CuotasVencidas = cuotasVencidas,
                CuotasSemana = cuotasSemana,
                MontoSemana = montoSemana,
                ProximosVencimientos = PanelDelDia.ProximosVencimientos(items, dia),
                TotalProximosVencimientos = PanelDelDia.ContarVencimientos(items, dia)
            };
        }

        /// <summary>
        /// Activa el filtro de la tarjeta tocada; si ya estaba activo, lo quita (tocar de nuevo
        /// la misma tarjeta vuelve a mostrar todo). Vuelve a la página 1.
        /// </summary>
        public void AlternarFiltroRapido(FiltroRapido filtro)
        {
            _filtroRapido = _filtroRapido == filtro ? FiltroRapido.Ninguno : filtro;
            _currentPage = 1;
            MostrarPaginaFiltrada();
            _view.MostrarFiltroRapido(_filtroRapido);
        }

        public void QuitarFiltroRapido()
        {
            if (_filtroRapido == FiltroRapido.Ninguno) return;
            AlternarFiltroRapido(_filtroRapido);
        }

        public async Task CargarListadoAsync()
        {
            var result = await _presupuestoController.GetListadoGeneralAsync();
            if (result != null && result.Success && result.Data != null)
            {
                _todosLosPresupuestos = result.Data.ToList();
                MostrarPaginaFiltrada();
            }
            else if (result != null && !string.IsNullOrEmpty(result.Message))
            {
                _view.MostrarError($"Error al cargar listado: {result.Message}", "Error de Sistema");
            }
        }

        /// <summary>
        /// Aplica el filtro de texto y DNI sobre TODOS los pacientes/presupuestos registrados
        /// (no solo los de la página actual) y vuelve a la página 1 del resultado filtrado.
        /// </summary>
        public void AplicarFiltro(string? search, string? searchDni)
        {
            _searchText = search?.Trim() ?? string.Empty;
            _searchDni = searchDni?.Trim() ?? string.Empty;
            _currentPage = 1;
            MostrarPaginaFiltrada();
        }

        /// <summary>
        /// Cambia el criterio de ordenamiento del listado general (Recientes, A-Z o Z-A)
        /// sobre todos los clientes y vuelve a la página 1.
        /// </summary>
        public void CambiarOrden(OrdenClientes nuevoOrden)
        {
            _ordenActual = nuevoOrden;
            _currentPage = 1;
            MostrarPaginaFiltrada();
        }

        private void MostrarPaginaFiltrada()
        {
            bool sinFiltro = string.IsNullOrEmpty(_searchText) && string.IsNullOrEmpty(_searchDni);
            IEnumerable<PresupuestoDetalleDto> query = sinFiltro
                ? _todosLosPresupuestos
                : _todosLosPresupuestos.Where(item => item != null && UiHelpers.CoincideFiltro(item, _searchText, _searchDni));

            if (_filtroRapido != FiltroRapido.Ninguno)
            {
                var hoy = DateTime.Today;
                query = query.Where(item => item != null && PanelDelDia.CumpleFiltro(item, _filtroRapido, hoy));
            }

            query = _ordenActual switch
            {
                OrdenClientes.AlfabeticoAsc => query
                    .OrderBy(p => p.Cliente ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                    .ThenByDescending(p => p.Id),
                OrdenClientes.AlfabeticoDesc => query
                    .OrderByDescending(p => p.Cliente ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                    .ThenByDescending(p => p.Id),
                _ => query
            };

            var filtrados = query.ToList();

            int totalCount = filtrados.Count;
            int size = _pageSize > 0 ? _pageSize : 10;
            int totalPages = (int)Math.Ceiling((double)totalCount / size);
            _totalPages = totalPages > 0 ? totalPages : 1;

            if (_currentPage > _totalPages) _currentPage = _totalPages;
            if (_currentPage < 1) _currentPage = 1;

            var itemsPagina = filtrados
                .Skip((_currentPage - 1) * size)
                .Take(size)
                .ToList();

            var paged = new PagedResult<PresupuestoDetalleDto>(itemsPagina, totalCount, _currentPage, size);
            _view.MostrarListado(paged);
        }

        public Task IrPaginaAnteriorAsync()
        {
            if (_currentPage > 1)
            {
                _currentPage--;
                MostrarPaginaFiltrada();
            }
            return Task.CompletedTask;
        }

        public Task IrPaginaSiguienteAsync()
        {
            if (_currentPage < _totalPages)
            {
                _currentPage++;
                MostrarPaginaFiltrada();
            }
            return Task.CompletedTask;
        }

        public Task CambiarTamanoPaginaAsync(int nuevoTamano)
        {
            if (nuevoTamano != _pageSize)
            {
                _pageSize = nuevoTamano;
                _currentPage = 1;
                MostrarPaginaFiltrada();
            }
            return Task.CompletedTask;
        }

        public async Task CargarAlertasAsync()
        {
            // Opción 1 del pedido: deudores agrupados por mes (MesAviso), todos los meses.
            // Traemos el listado general (todos los presupuestos activos) y filtramos/agrupamos
            // los que tienen saldo pendiente en el coordinador -> la vista solo pinta.
            var result = await _presupuestoController.GetListadoGeneralAsync();
            if (!result.Success || result.Data == null)
            {
                if (result != null && !string.IsNullOrEmpty(result.Message))
                    _view.MostrarError($"Error al cargar deudores por mes: {result.Message}", "Error de Sistema");
                return;
            }

            ActualizarAlertasDesdeListado(result.Data);
        }

        private void ActualizarAlertasDesdeListado(IEnumerable<PresupuestoDetalleDto> listado)
        {
            // Solo cuenta como deudor quien tiene pagos ATRASADOS (cuotas vencidas sin pagar). Un
            // presupuesto recién creado con cuotas a futuro ya no aparece. Sin plan de pagos se
            // mantiene la regla anterior (todo saldo pendiente).
            var hoy = DateTime.Today;
            _ultimosGrupos = AgrupadorDeudores.AgruparPorMes(
                listado.Where(p => PanelDelDia.EsDeudorAtrasado(p, hoy)), DateTime.Now.Month);
            _view.MostrarAlertas(_ultimosGrupos, _alertasDescartadas);
        }

        public void VerAlertasSolicitado()
        {
            _alertasDescartadas = false;
            _view.MostrarAlertas(_ultimosGrupos, _alertasDescartadas);
        }

        public void AceptarAlertasSolicitado()
        {
            _alertasDescartadas = true;
            _view.MostrarAlertas(_ultimosGrupos, _alertasDescartadas);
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
