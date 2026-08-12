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
                Stroke = new SolidColorBrush(Color.FromRgb(71, 85, 105)), StrokeThickness = 1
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
                    Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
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
                        Foreground = new SolidColorBrush(Colors.White),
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
