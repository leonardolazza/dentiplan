using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Models.DTOs;

namespace BudgetManager
{
    /// <summary>
    /// Ventana de detalle del reporte de ingresos por mes/año.
    /// Reutiliza la misma lógica que antes vivía en la pestaña Reportes del MainWindow.
    /// </summary>
    public partial class ReportesIngresosWindow : Window
    {
        private readonly IPagoController _pagoController;

        public ReportesIngresosWindow(IPagoController pagoController)
        {
            _pagoController = pagoController;
            InitializeComponent();
            Loaded += ReportesIngresosWindow_Loaded;
        }

        private void ReportesIngresosWindow_Loaded(object sender, RoutedEventArgs e)
        {
            CargarCombos();
            _ = CargarReporteIngresosAsync();
        }

        private void CargarCombos()
        {
            if (cmbReporteMes != null)
            {
                cmbReporteMes.Items.Clear();
                string[] meses = { "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre" };
                foreach (var mes in meses) cmbReporteMes.Items.Add(mes);
                cmbReporteMes.SelectedIndex = DateTime.Now.Month - 1;
            }
            if (cmbReporteAnio != null)
            {
                cmbReporteAnio.Items.Clear();
                int anioActual = DateTime.Now.Year;
                for (int a = anioActual - 3; a <= anioActual + 1; a++)
                    cmbReporteAnio.Items.Add(a.ToString());
                cmbReporteAnio.SelectedIndex = cmbReporteAnio.Items.Count - 3; // año actual
            }
        }

        private void BtnGenerarReporte_Click(object sender, RoutedEventArgs e)
        {
            _ = CargarReporteIngresosAsync();
        }

        private async Task CargarReporteIngresosAsync()
        {
            if (_pagoController == null || cmbReporteMes == null || cmbReporteAnio == null) return;

            int mes = (cmbReporteMes.SelectedIndex >= 0 ? cmbReporteMes.SelectedIndex + 1 : DateTime.Now.Month);
            int anio = int.TryParse(cmbReporteAnio.SelectedItem?.ToString(), out int a) ? a : DateTime.Now.Year;

            var result = await _pagoController.GetReporteIngresosAsync(mes, anio);
            if (!result.Success || result.Data == null)
            {
                MessageBox.Show(result.Message ?? "No se pudo generar el reporte.", "Reporte de Ingresos", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var ingresos = result.Data.ToList();
            if (dgvReporteIngresos != null)
                dgvReporteIngresos.ItemsSource = ingresos;

            decimal total = ingresos.Sum(i => i.MontoPagado);
            if (lblReporteTotal != null)
                lblReporteTotal.Text = total.ToString("C2", CultureInfo.GetCultureInfo("es-AR"));
        }
    }
}
