using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Services;

namespace BudgetManager
{
    /// <summary>
    /// Herramientas → Estado de cuentas: todos los saldos en detalle.
    /// Pestaña "Por paciente" (cada presupuesto con su plan de cuotas) y pestaña "Por mes"
    /// (presupuestos × meses con lo que falta cobrar en cada uno). Exporta a Excel (CSV) y PDF.
    /// Los cálculos están en <see cref="EstadoCuentas"/>; esta ventana solo los muestra.
    /// </summary>
    public partial class EstadoCuentasWindow : Window
    {
        private const string OrigenLog = "EstadoCuentas";
        private readonly IPresupuestoController _presupuestoController;
        private readonly DateTime _hoy = DateTime.Today;
        private static readonly CultureInfo EsAR = new("es-AR");

        private List<CuentaPacienteDto> _cuentas = new();
        private List<CuentaPacienteDto> _cuentasFiltradas = new();
        private CalendarioCobranzaDto _calendario = new();
        private ResumenEstadoCuentasDto _resumen = new();

        /// <summary>Presupuesto elegido con "Abrir presupuesto" o doble clic; null si se cerró sin elegir.</summary>
        public int? PresupuestoParaAbrir { get; private set; }

        public EstadoCuentasWindow(IPresupuestoController presupuestoController)
        {
            _presupuestoController = presupuestoController;
            InitializeComponent();
            Loaded += async (_, _) => await CargarAsync();
        }

        private async Task CargarAsync()
        {
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                var res = await _presupuestoController.GetListadoGeneralAsync();
                if (res == null || !res.Success || res.Data == null)
                {
                    MessageBox.Show(res?.Message ?? "No se pudieron cargar los presupuestos.", "Estado de cuentas",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var listado = res.Data.ToList();
                _resumen = EstadoCuentas.Resumen(listado, _hoy);
                _cuentas = EstadoCuentas.Cuentas(listado, _hoy);
                _calendario = EstadoCuentas.Calendario(listado, _hoy);

                MostrarResumen();
                AplicarFiltros();
                ArmarCalendario();
            }
            catch (Exception ex)
            {
                GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, OrigenLog);
                MessageBox.Show($"No se pudo armar el estado de cuentas: {ex.Message}", "Estado de cuentas",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        // ------------------------------------------------------------------
        //  Resumen
        // ------------------------------------------------------------------

        private void MostrarResumen()
        {
            var r = _resumen;
            lblSaldoTotal.Text = EstadoCuentas.Pesos(r.SaldoTotal);
            lblSaldoDetalle.Text = $"{Plural(r.PresupuestosConSaldo, "presupuesto", "presupuestos")} · {Plural(r.PacientesConSaldo, "paciente", "pacientes")}";

            lblAtrasado.Text = EstadoCuentas.Pesos(r.Atrasado);
            lblAtrasadoDetalle.Text = r.PacientesAtrasados == 0
                ? "Nadie atrasado ✓"
                : Plural(r.PacientesAtrasados, "paciente atrasado", "pacientes atrasados");

            lblTituloEsteMes.Text = $"A COBRAR EN {EsAR.DateTimeFormat.GetMonthName(_hoy.Month).ToUpper(EsAR)}";
            lblEsteMes.Text = EstadoCuentas.Pesos(r.ACobrarEsteMes);

            lblProximos.Text = EstadoCuentas.Pesos(r.ACobrarProximos3Meses);
            var primero = _hoy.AddMonths(1);
            var ultimo = _hoy.AddMonths(3);
            lblProximosDetalle.Text = $"De {EsAR.DateTimeFormat.GetMonthName(primero.Month)} a {EsAR.DateTimeFormat.GetMonthName(ultimo.Month)}";
        }

        private static string Plural(int n, string singular, string plural) => n == 1 ? $"1 {singular}" : $"{n} {plural}";

        // ------------------------------------------------------------------
        //  Pestaña "Por paciente"
        // ------------------------------------------------------------------

        private void Filtros_Changed(object sender, RoutedEventArgs e) => AplicarFiltros();

        private void AplicarFiltros()
        {
            // Los CheckBox disparan el evento durante InitializeComponent, antes de que exista todo.
            if (dgvCuentas == null || txtBuscar == null || chkSoloConSaldo == null || chkSoloAtrasados == null || lblPieCuentas == null)
                return;

            _cuentasFiltradas = _cuentas
                .Where(c => EstadoCuentas.CumpleFiltro(c, txtBuscar.Text, chkSoloConSaldo.IsChecked == true, chkSoloAtrasados.IsChecked == true))
                .ToList();
            dgvCuentas.ItemsSource = _cuentasFiltradas;

            string pie = $"{_cuentasFiltradas.Count} de {_cuentas.Count} presupuestos · saldo de la lista: " +
                         EstadoCuentas.Pesos(_cuentasFiltradas.Sum(c => c.Saldo)) +
                         " · Tocá una fila para ver sus cuotas; con doble clic se abre en el editor.";
            if (_resumen.PresupuestosSinPlan > 0)
                pie += $"\n{Plural(_resumen.PresupuestosSinPlan, "presupuesto con saldo no tiene", "presupuestos con saldo no tienen")} " +
                       $"plan de cuotas con fechas ({EstadoCuentas.Pesos(_resumen.SaldoSinPlan)}): su saldo cuenta en el total pero no en los meses.";
            lblPieCuentas.Text = pie;
            ActualizarBotonAbrir();
        }

        private void DgvCuentas_SelectionChanged(object sender, SelectionChangedEventArgs e) => ActualizarBotonAbrir();

        private void DgvCuentas_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dgvCuentas.SelectedItem is CuentaPacienteDto c) Abrir(c.IdPresupuesto);
        }

        // ------------------------------------------------------------------
        //  Pestaña "Por mes": las columnas dependen de los meses, se arman acá
        // ------------------------------------------------------------------

        private void ArmarCalendario()
        {
            dgvCalendario.Columns.Clear();
            var izquierda = TryFindResource("Izquierda") as Style;
            var derecha = TryFindResource("Derecha") as Style;
            var encabezado = TryFindResource("Encabezado") as Style;

            dgvCalendario.Columns.Add(new DataGridTextColumn
            {
                Header = "Paciente · presupuesto",
                Binding = new Binding(nameof(FilaCalendarioDto.Cliente)),
                Width = new DataGridLength(230),
                ElementStyle = izquierda
            });

            for (int i = 0; i < _calendario.Meses.Count; i++)
            {
                var mes = _calendario.Meses[i];
                var col = new DataGridTextColumn
                {
                    Header = mes.EsMesActual ? mes.Titulo + " (hoy)" : mes.Titulo,
                    Binding = new Binding($"Celdas[{i}].Texto"),
                    Width = new DataGridLength(118),
                    ElementStyle = derecha,
                    CellStyle = EstiloCelda(i)
                };
                if (mes.EsMesActual && encabezado != null)
                {
                    var actual = new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader), encabezado);
                    actual.Setters.Add(new Setter(BackgroundProperty, new SolidColorBrush(Color.FromRgb(204, 251, 241))));
                    col.HeaderStyle = actual;
                }
                dgvCalendario.Columns.Add(col);
            }

            var estiloTotal = new Style(typeof(TextBlock), derecha);
            estiloTotal.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Bold));
            dgvCalendario.Columns.Add(new DataGridTextColumn
            {
                Header = "Total que falta",
                Binding = new Binding(nameof(FilaCalendarioDto.FaltaTexto)),
                Width = new DataGridLength(125),
                ElementStyle = estiloTotal
            });

            dgvCalendario.ItemsSource = _calendario.Filas;

            int filas = _calendario.Filas.Count(f => !f.EsTotal);
            lblPieCalendario.Text = filas == 0 ? "No hay presupuestos con plan de cuotas." : $"· {Plural(filas, "presupuesto", "presupuestos")} con plan de cuotas";
        }

        /// <summary>Color de fondo según el estado de la celda, y el detalle de las cuotas en el tooltip.</summary>
        private static Style EstiloCelda(int i)
        {
            var estilo = new Style(typeof(DataGridCell));
            estilo.Setters.Add(new Setter(BorderThicknessProperty, new Thickness(0)));
            estilo.Setters.Add(new Setter(ToolTipProperty, new Binding($"Celdas[{i}].Detalle")));

            var seleccionada = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
            seleccionada.Setters.Add(new Setter(BackgroundProperty, new SolidColorBrush(Color.FromRgb(204, 251, 241))));
            seleccionada.Setters.Add(new Setter(ForegroundProperty, new SolidColorBrush(Color.FromRgb(15, 23, 42))));
            estilo.Triggers.Add(seleccionada);

            void Color_(string estado, byte r, byte g, byte b, byte fr, byte fg, byte fb)
            {
                var t = new DataTrigger { Binding = new Binding($"Celdas[{i}].Estado"), Value = estado };
                t.Setters.Add(new Setter(BackgroundProperty, new SolidColorBrush(Color.FromRgb(r, g, b))));
                t.Setters.Add(new Setter(ForegroundProperty, new SolidColorBrush(Color.FromRgb(fr, fg, fb))));
                estilo.Triggers.Add(t);
            }
            Color_("Pagada", 220, 252, 231, 22, 101, 52);
            Color_("Parcial", 254, 243, 199, 146, 64, 14);
            Color_("Vencida", 254, 226, 226, 153, 27, 27);
            Color_("PorVencer", 248, 250, 252, 15, 23, 42);

            // Sin cuotas en ese mes: sin tooltip.
            var vacia = new DataTrigger { Binding = new Binding($"Celdas[{i}].Estado"), Value = string.Empty };
            vacia.Setters.Add(new Setter(ToolTipProperty, null));
            estilo.Triggers.Add(vacia);
            return estilo;
        }

        private void DgvCalendario_SelectionChanged(object sender, SelectionChangedEventArgs e) => ActualizarBotonAbrir();

        private void DgvCalendario_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dgvCalendario.SelectedItem is FilaCalendarioDto f && !f.EsTotal) Abrir(f.IdPresupuesto);
        }

        // ------------------------------------------------------------------
        //  Abrir en el editor
        // ------------------------------------------------------------------

        private int? IdSeleccionado()
        {
            if (tabVistas?.SelectedIndex == 1)
                return dgvCalendario?.SelectedItem is FilaCalendarioDto f && !f.EsTotal ? f.IdPresupuesto : null;
            return dgvCuentas?.SelectedItem is CuentaPacienteDto c ? c.IdPresupuesto : null;
        }

        private void ActualizarBotonAbrir()
        {
            if (btnAbrirPresupuesto != null) btnAbrirPresupuesto.IsEnabled = IdSeleccionado() != null;
        }

        private void BtnAbrirPresupuesto_Click(object sender, RoutedEventArgs e)
        {
            var id = IdSeleccionado();
            if (id != null) Abrir(id.Value);
        }

        private void Abrir(int idPresupuesto)
        {
            if (idPresupuesto <= 0) return;
            PresupuestoParaAbrir = idPresupuesto;
            DialogResult = true;
        }

        // ------------------------------------------------------------------
        //  Exportar
        // ------------------------------------------------------------------

        private string NombreBase => $"Estado_de_cuentas_{_hoy:yyyy-MM-dd}";

        private void BtnExportarExcel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = NombreBase + ".csv",
                    Filter = "Planilla CSV compatible con Excel (*.csv)|*.csv",
                    Title = "Exportar estado de cuentas a Excel (CSV)"
                };
                if (sfd.ShowDialog(this) != true) return;

                string csv = EstadoCuentas.ConstruirCsv(_resumen, _cuentasFiltradas, _calendario, _hoy);
                // UTF-8 con BOM para que Excel reconozca tildes y símbolos.
                System.IO.File.WriteAllText(sfd.FileName, csv, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                AbrirArchivo(sfd.FileName);
            }
            catch (Exception ex)
            {
                GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, OrigenLog);
                MessageBox.Show($"No se pudo exportar a Excel: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportarPdf_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = NombreBase + ".pdf",
                    Filter = "Documento PDF (*.pdf)|*.pdf",
                    Title = "Exportar estado de cuentas a PDF"
                };
                if (sfd.ShowDialog(this) != true) return;

                PresupuestoPdfGenerator.GenerarPdfEstadoCuentas(sfd.FileName, _resumen, _cuentasFiltradas, _calendario, _hoy);
                AbrirArchivo(sfd.FileName);
            }
            catch (Exception ex)
            {
                GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, OrigenLog);
                MessageBox.Show($"No se pudo exportar el PDF: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void AbrirArchivo(string path)
        {
            if (!System.IO.File.Exists(path) || new System.IO.FileInfo(path).Length == 0) return;
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch
            {
                MessageBox.Show($"Archivo guardado en:\n{path}", "Exportar", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
