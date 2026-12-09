using System.Collections.Generic;
using BudgetManager.Models.DTOs;
using BudgetManager.Services;

namespace BudgetManager.Coordinadores
{
    /// <summary>
    /// Diálogos y navegación comunes a ambas vistas (evita duplicar firmas).
    /// </summary>
    public interface IViewBase
    {
        void MostrarError(string mensaje, string titulo);
        void MostrarAdvertencia(string mensaje, string titulo);
        void MostrarInfo(string mensaje, string titulo);
        void MostrarTab(int index);
    }

    /// <summary>
    /// Contrato de la vista para el grupo "Presupuestos" (alta, listado, filtro, paginación, alertas).
    /// La vista es tonta: solo lee/escribe sus controles. El coordinador decide cuándo.
    /// </summary>
    public interface IPresupuestoView : IViewBase
    {
        void MostrarListado(PagedResult<PresupuestoDetalleDto> paged);
        void MostrarAlertas(IEnumerable<GrupoDeudorMes> gruposDeudores, bool alertasDescartadas);
        void MostrarResumenDashboard(ResumenDashboardDto resumen);
        void LimpiarAlta();
        void InicializarFechasAlta();
        void CargarMesesAlta();
        void ConectarAutocompletadoTratamientos();
        CreatePresupuestoUnificadoDto LeerDatosAlta();
        void AutocompletarClienteExistente(ClienteDto? cliente);

        /// <summary>Marca la tarjeta del filtro activo y muestra el aviso "Filtro: ... ✕" (Ninguno = sin filtro).</summary>
        void MostrarFiltroRapido(FiltroRapido filtro);
    }

    /// <summary>
    /// Contrato de la vista para el grupo "Editor de presupuesto".
    /// </summary>
    public interface IEditorView : IViewBase
    {
        void CargarPresupuesto(PresupuestoDto presupuesto, ClienteDto? cliente, IEnumerable<CuotaDto> cuotas, decimal saldoRestante);
        void LimpiarCamposCuotas();
        void RecargarAnotaciones(IEnumerable<AnotacionDto> notas);
        void RecargarPagos(IEnumerable<PagoDto> pagos);
        void SetDniWarningVisible(bool visible);
        void LimpiarEditor();
        void LimpiarMontoPago();
        UpdatePresupuestoDto LeerDatosEdicion();

        // Estado de la edición activa (lo mantiene la vista; el coordinador lo lee).
        int EdicionPresupuestoId { get; }
        int EdicionClienteId { get; }
        string EdicionDniOriginal { get; }
        string EdicionNuevoDni { get; }
        decimal EdicionMontoPago { get; }
        string EdicionModalidadPago { get; }
        string EdicionNuevaAnotacion { get; }

        // Exportar PDF
        EditorPdfInput LeerDatosPdf();
        string? MostrarSaveFileDialog(string nombreSugerido);
        void AbrirArchivo(string path);

        bool Confirmar(string mensaje, string titulo, bool peligroso = false);
    }

    /// <summary>
    /// Datos del formulario de edición necesarios para generar el PDF.
    /// La vista los recolecta desde sus controles; el coordinador no toca UI.
    /// </summary>
    public class EditorPdfInput
    {
        public int PresupuestoId { get; set; }
        public int ClienteId { get; set; }
        public string NombreCliente { get; set; } = string.Empty;
        public string ContactoCliente { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Tratamiento { get; set; } = string.Empty;
        public string Doctor { get; set; } = string.Empty;
        public string Estado { get; set; } = string.Empty;
        public int ValidezDias { get; set; }
        public decimal MontoTotal { get; set; }
        public List<CuotaDto> Cuotas { get; set; } = new();
    }
}
