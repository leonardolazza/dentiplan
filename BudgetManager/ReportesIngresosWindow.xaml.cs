using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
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
        private readonly CultureInfo _culture = CultureInfo.GetCultureInfo("es-AR");
        // ID-019: datos del grafico cacheados tras la unica consulta; el resize solo redibuja.
        private List<IngresoMensualDto>? _datosGrafico;
        private List<ReporteIngresoDto> _ingresosPeriodoActual = new();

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
            if (graficoCanvas != null)
                // ID-019: el resize SOLO redibuja con los datos ya cargados (cacheados),
                // no re-consulta la DB en cada evento SizeChanged.
                graficoCanvas.SizeChanged += (s, ev) => RedibujarGrafico();
            _ = CargarDatosGraficoAsync();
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
                var (anios, indiceActual) = AniosParaCombo(DateTime.Now.Year);
                foreach (var a in anios) cmbReporteAnio.Items.Add(a);
                cmbReporteAnio.SelectedIndex = indiceActual;
            }
        }

        /// <summary>
        /// Años del combo (3 anteriores, el actual y el siguiente) y la posición del año actual.
        /// Antes se elegía Items.Count - 3, que es el año ANTERIOR: el reporte abría vacío.
        /// </summary>
        public static (List<string> anios, int indiceActual) AniosParaCombo(int anioActual)
        {
            var anios = new List<string>();
            for (int a = anioActual - 3; a <= anioActual + 1; a++)
                anios.Add(a.ToString());
            return (anios, anios.IndexOf(anioActual.ToString()));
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
            _ingresosPeriodoActual = ingresos;
            if (dgvReporteIngresos != null)
                dgvReporteIngresos.ItemsSource = ingresos;

            var (efectivo, transferencia, tarjeta, total) = CalcularDesglosePorModalidad(ingresos);
            if (lblSubtotalEfectivo != null)
                lblSubtotalEfectivo.Text = $"Efectivo: {efectivo.ToString("C2", _culture)}";
            if (lblSubtotalTransferencia != null)
                lblSubtotalTransferencia.Text = $"Transferencia: {transferencia.ToString("C2", _culture)}";
            if (lblSubtotalTarjeta != null)
                lblSubtotalTarjeta.Text = $"Tarjeta: {tarjeta.ToString("C2", _culture)}";
            if (lblReporteTotal != null)
                lblReporteTotal.Text = total.ToString("C2", _culture);
        }

        /// <summary>
        /// Calcula los subtotales de ingresos por medio de pago (Efectivo, Transferencia, Tarjeta) y el total general.
        /// </summary>
        public static (decimal Efectivo, decimal Transferencia, decimal Tarjeta, decimal Total) CalcularDesglosePorModalidad(
            IEnumerable<ReporteIngresoDto>? ingresos)
        {
            var lista = (ingresos ?? Array.Empty<ReporteIngresoDto>()).ToList();
            decimal efectivo = lista
                .Where(i => string.IsNullOrWhiteSpace(i.Modalidad) || i.Modalidad.Equals("Efectivo", StringComparison.OrdinalIgnoreCase))
                .Sum(i => i.MontoPagado);
            decimal transferencia = lista
                .Where(i => string.Equals(i.Modalidad, "Transferencia", StringComparison.OrdinalIgnoreCase))
                .Sum(i => i.MontoPagado);
            decimal tarjeta = lista
                .Where(i => string.Equals(i.Modalidad, "Tarjeta", StringComparison.OrdinalIgnoreCase))
                .Sum(i => i.MontoPagado);
            decimal total = lista.Sum(i => i.MontoPagado);
            return (efectivo, transferencia, tarjeta, total);
        }

        /// <summary>
        /// Construye el contenido CSV (con separador ';' estándar para Excel en español) del reporte de ingresos,
        /// incluyendo las filas de detalle y el resumen de subtotales al final.
        /// </summary>
        public static string ConstruirCsvReporteIngresos(IEnumerable<ReporteIngresoDto>? ingresos, string periodo)
        {
            var culture = CultureInfo.GetCultureInfo("es-AR");
            var lista = (ingresos ?? Array.Empty<ReporteIngresoDto>()).ToList();
            var (efectivo, transferencia, tarjeta, total) = CalcularDesglosePorModalidad(lista);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Reporte de Ingresos - {EscaparCsv(periodo)}");
            sb.AppendLine("Fecha;Paciente;Tratamiento;Medio de Pago;Monto");

            foreach (var item in lista)
            {
                string fecha = item.FechaPago.ToString("dd/MM/yyyy");
                string paciente = EscaparCsv(item.NombreCliente);
                string trat = EscaparCsv(item.Tratamiento);
                string medio = EscaparCsv(string.IsNullOrWhiteSpace(item.Modalidad) ? "Efectivo" : item.Modalidad);
                string monto = item.MontoPagado.ToString("0.00", culture);
                sb.AppendLine($"{fecha};{paciente};{trat};{medio};{monto}");
            }

            sb.AppendLine();
            sb.AppendLine($";;;Subtotal Efectivo;{efectivo.ToString("0.00", culture)}");
            sb.AppendLine($";;;Subtotal Transferencia;{transferencia.ToString("0.00", culture)}");
            sb.AppendLine($";;;Subtotal Tarjeta;{tarjeta.ToString("0.00", culture)}");
            sb.AppendLine($";;;TOTAL GENERAL;{total.ToString("0.00", culture)}");
            return sb.ToString();
        }

        private static string EscaparCsv(string? valor)
        {
            if (string.IsNullOrEmpty(valor)) return string.Empty;
            string limpio = valor.Replace("\r", " ").Replace("\n", " ").Trim();
            if (limpio.Contains(';') || limpio.Contains('"'))
                return $"\"{limpio.Replace("\"", "\"\"")}\"";
            return limpio;
        }

        private (string mesNombre, int anio) ObtenerPeriodoSeleccionado()
        {
            string mesNombre = cmbReporteMes?.SelectedItem?.ToString() ?? _culture.DateTimeFormat.GetMonthName(DateTime.Now.Month);
            int anio = int.TryParse(cmbReporteAnio?.SelectedItem?.ToString(), out int a) ? a : DateTime.Now.Year;
            return (mesNombre, anio);
        }

        private void BtnExportarCsv_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var (mesNombre, anio) = ObtenerPeriodoSeleccionado();
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"Reporte_Ingresos_{mesNombre}_{anio}.csv",
                    Filter = "Planilla CSV compatible con Excel (*.csv)|*.csv",
                    Title = "Exportar Reporte de Ingresos a CSV (Excel)"
                };
                if (sfd.ShowDialog() != true) return;

                string csv = ConstruirCsvReporteIngresos(_ingresosPeriodoActual, $"{mesNombre} {anio}");
                // UTF-8 con BOM para que Excel en Windows reconozca tildes y símbolos de inmediato
                System.IO.File.WriteAllText(sfd.FileName, csv, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show($"Reporte exportado con éxito en:\n{sfd.FileName}", "Exportar a Excel (CSV)", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo exportar el archivo CSV: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportarPdf_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var (mesNombre, anio) = ObtenerPeriodoSeleccionado();
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"Reporte_Ingresos_{mesNombre}_{anio}.pdf",
                    Filter = "Documento PDF (*.pdf)|*.pdf",
                    Title = "Exportar Reporte de Ingresos a PDF"
                };
                if (sfd.ShowDialog() != true) return;

                PresupuestoPdfGenerator.GenerarPdfReporteIngresos(sfd.FileName, mesNombre, anio, _ingresosPeriodoActual);
                if (System.IO.File.Exists(sfd.FileName) && new System.IO.FileInfo(sfd.FileName).Length > 0)
                {
                    var psi = new System.Diagnostics.ProcessStartInfo(sfd.FileName) { UseShellExecute = true };
                    System.Diagnostics.Process.Start(psi);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo exportar el reporte en PDF: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Consulta los ingresos por mes (UNICA vez) y cachea el resultado en <see cref="_datosGrafico"/>.
        /// Luego dispara el redibujado. El resize llama solo a <see cref="RedibujarGrafico"/>.
        /// </summary>
        private async Task CargarDatosGraficoAsync()
        {
            if (_pagoController == null) return;

            var hoy = DateTime.Now;
            var hasta = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(1).AddDays(-1);
            var desde = hasta.AddMonths(-11);

            var result = await _pagoController.GetIngresosPorMesAsync(desde, hasta);
            _datosGrafico = (result.Success && result.Data != null)
                ? result.Data.ToList()
                : new List<IngresoMensualDto>();

            RedibujarGrafico();
        }

        /// <summary>
        /// Dibuja el grafico de barras (WPF nativo) usando los datos ya cacheados en
        /// <see cref="_datosGrafico"/>. No consulta la DB (ID-019): es seguro llamarlo en cada resize.
        /// </summary>
        private void RedibujarGrafico()
        {
            if (graficoCanvas == null) return;

            double w = graficoCanvas.ActualWidth;
            double h = graficoCanvas.ActualHeight;
            if (w <= 0 || h <= 0) return;

            var datos = _datosGrafico ?? new List<IngresoMensualDto>();
            var hoy = DateTime.Now;
            var hasta = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(1).AddDays(-1);
            var desde = hasta.AddMonths(-11);

            var porMes = datos.ToDictionary(d => (d.Anio, d.Mes), d => d.Total);
            var meses = new List<(int anio, int mes, decimal total)>(12);
            for (int i = 0; i < 12; i++)
            {
                var dt = desde.AddMonths(i);
                porMes.TryGetValue((dt.Year, dt.Month), out decimal t);
                meses.Add((dt.Year, dt.Month, t));
            }

            graficoCanvas.Children.Clear();

            double padL = 10, padR = 10, padT = 12, padB = 26;
            double areaW = w - padL - padR;
            double areaH = h - padT - padB;
            double baseY = padT + areaH;
            double max = (double)meses.Max(m => m.total);
            if (max <= 0) max = 1.0;

            double gap = areaW / 12;
            double barW = gap * 0.6;

            // Linea base del eje
            graficoCanvas.Children.Add(new Line
            {
                X1 = padL, Y1 = baseY, X2 = w - padR, Y2 = baseY,
                Stroke = new SolidColorBrush(Color.FromRgb(203, 213, 225)), StrokeThickness = 1
            });

            for (int i = 0; i < 12; i++)
            {
                var m = meses[i];
                double bh = (double)m.total / max * areaH;
                double x = padL + i * gap + (gap - barW) / 2;
                double y = baseY - bh;

                if (bh > 0.5)
                {
                    graficoCanvas.Children.Add(new Rectangle
                    {
                        Width = barW,
                        Height = bh,
                        Fill = new SolidColorBrush(Color.FromRgb(13, 148, 136)),
                        RadiusX = 3,
                        RadiusY = 3,
                        SnapsToDevicePixels = true
                    });
                    Canvas.SetLeft(graficoCanvas.Children[graficoCanvas.Children.Count - 1], x);
                    Canvas.SetTop(graficoCanvas.Children[graficoCanvas.Children.Count - 1], y);
                }

                // Etiqueta del mes (abreviada, es-AR)
                var tbMes = new TextBlock
                {
                    Text = _culture.DateTimeFormat.GetAbbreviatedMonthName(m.mes),
                    Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
                    FontSize = 11
                };
                tbMes.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(tbMes, x + barW / 2 - tbMes.DesiredSize.Width / 2);
                Canvas.SetTop(tbMes, baseY + 4);
                graficoCanvas.Children.Add(tbMes);

                // Monto sobre la barra (si hay)
                if (m.total > 0)
                {
                    var tbVal = new TextBlock
                    {
                        Text = m.total.ToString("C0", _culture),
                        Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold
                    };
                    tbVal.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Canvas.SetLeft(tbVal, x + barW / 2 - tbVal.DesiredSize.Width / 2);
                    Canvas.SetTop(tbVal, Math.Max(padT, y - 18));
                    graficoCanvas.Children.Add(tbVal);
                }
            }
        }
    }
}
