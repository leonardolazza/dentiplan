using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using BudgetManager.Controllers;
using BudgetManager.Coordinadores;
using BudgetManager.Helpers;
using BudgetManager.Models.Catalogos;
using BudgetManager.Models.DTOs;

namespace BudgetManager
{
    /// <summary>
    /// Lógica de interacción para MainWindow.xaml.
    /// Actúa como VISTA (implementa IPresupuestoView / IEditorView): sus métodos solo
    /// leen/escriben controles. Toda la orquestación vive en los Coordinadores.
    /// </summary>
    public partial class MainWindow : Window, IPresupuestoView, IEditorView
    {
        private readonly ClienteController _clienteController;
        private readonly PresupuestoController _presupuestoController;
        private readonly PagoController _pagoController;
        private readonly AnotacionController _anotacionController;

        private readonly PresupuestoCoordinator _presupuestoCoordinator;
        private readonly EditorCoordinator _editorCoordinator;

        // --- Estado de edición (lo mantiene la vista; lo lee el EditorCoordinator) ---
        private int _currentEditClienteId = -1;
        private int _currentEditBudgetId = -1;
        private string _originalEditDni = string.Empty;
        private bool _alertsDismissed = false;

        // Lista local de la página actual para filtrado en memoria
        private IEnumerable<PresupuestoDetalleDto> _listadoGeneral = new List<PresupuestoDetalleDto>();

        public MainWindow(
            ClienteController clienteController,
            PresupuestoController presupuestoController,
            PagoController pagoController,
            AnotacionController anotacionController)
        {
            _clienteController = clienteController;
            _presupuestoController = presupuestoController;
            _pagoController = pagoController;
            _anotacionController = anotacionController;

            _presupuestoCoordinator = new PresupuestoCoordinator(_presupuestoController, this);
            _editorCoordinator = new EditorCoordinator(
                _presupuestoController, _clienteController, _pagoController,
                _anotacionController, this, _presupuestoCoordinator);

            InitializeComponent();

            this.Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await _presupuestoCoordinator.CargarInicialAsync();
        }

        // ===================================================================
        //  Eventos del XAML -> delegan a los coordinadores (o a lógica de vista)
        // ===================================================================

        private void TxtPresMonto_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtPresMonto == null || txtPagoSenaMonto == null || txtPagoC1Monto == null || txtPagoC2Monto == null || txtPagoC3Monto == null) return;

            string text = txtPresMonto.Text?.Trim() ?? "";
            if (decimal.TryParse(text.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal total) && total > 0)
            {
                decimal sena = Math.Round(total * 0.40m, 2);
                decimal cuota = Math.Round(total * 0.20m, 2);
                decimal cuota3 = total - (sena + cuota + cuota);

                txtPagoSenaMonto.Text = sena.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                txtPagoC1Monto.Text = cuota.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                txtPagoC2Monto.Text = cuota.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                txtPagoC3Monto.Text = cuota3.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                txtPagoSenaMonto.Text = "0.00";
                txtPagoC1Monto.Text = "0.00";
                txtPagoC2Monto.Text = "0.00";
                txtPagoC3Monto.Text = "0.00";
            }
        }

        private void TxtPagoBuscar_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltro();

        private async void BtnPaginaAnterior_Click(object sender, RoutedEventArgs e) => await _presupuestoCoordinator.IrPaginaAnteriorAsync();
        private async void BtnPaginaSiguiente_Click(object sender, RoutedEventArgs e) => await _presupuestoCoordinator.IrPaginaSiguienteAsync();

        private async void CmbPageSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbPageSize?.SelectedItem is ComboBoxItem item && int.TryParse(item.Content?.ToString(), out int newSize))
                await _presupuestoCoordinator.CambiarTamanoPaginaAsync(newSize);
        }

        private void BtnVerAlertas_Click(object sender, RoutedEventArgs e) => _presupuestoCoordinator.VerAlertasSolicitado();
        private void BtnAceptarAlerta_Click(object sender, RoutedEventArgs e) => _presupuestoCoordinator.AceptarAlertasSolicitado();

        private async void BtnGuardarUnificado_Click(object sender, RoutedEventArgs e) => await _presupuestoCoordinator.GuardarUnificadoAsync();

        private void DgvPresupuestos_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (dgvPresupuestos == null) return;
                if (dgvPresupuestos.SelectedItem is PresupuestoDetalleDto selected && selected != null && selected.Id > 0)
                    _ = _editorCoordinator.CargarPresupuestoAsync(selected.Id);
            }
            catch (Exception) { /* prevención de cuelgue si no hay fila */ }
        }

        private void BtnAlertaCobrar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int id)
                _ = _editorCoordinator.CargarPresupuestoAsync(id);
        }

        private void TxtEditDni_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (lblEditDniWarning == null || txtEditDni == null) return;
            lblEditDniWarning.Visibility = (txtEditDni.Text?.Trim() != (_originalEditDni ?? string.Empty)) ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void BtnGuardarEdicion_Click(object sender, RoutedEventArgs e) => await _editorCoordinator.GuardarEdicionAsync();
        private void BtnCancelarEdicion_Click(object sender, RoutedEventArgs e) => _editorCoordinator.CancelarEdicion();
        private async void BtnEliminarCliente_Click(object sender, RoutedEventArgs e) => await _editorCoordinator.EliminarClienteAsync();
        private async void BtnEditRegistrarPago_Click(object sender, RoutedEventArgs e) => await _editorCoordinator.RegistrarPagoAsync();
        private async void BtnEditAgregarAnotacion_Click(object sender, RoutedEventArgs e) => await _editorCoordinator.AgregarAnotacionAsync();
        private async void BtnExportarPdf_Click(object sender, RoutedEventArgs e) => await _editorCoordinator.ExportarPdfAsync();

        private void BtnEditarAranceles_Click(object sender, RoutedEventArgs e)
        {
            var editor = new EditorArancelesWindow { Owner = this };
            editor.ShowDialog();
        }

        private void DecimalTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
            => UiHelpers.HandleDecimalPreviewTextInput(sender, e);

        // ===================================================================
        //  IPresupuestoView / IEditorView — implementación (vista tonta)
        // ===================================================================

        public void MostrarListado(PagedResult<PresupuestoDetalleDto> paged)
        {
            _listadoGeneral = paged.Items ?? new List<PresupuestoDetalleDto>();
            if (lblInfoPaginacion != null)
                lblInfoPaginacion.Text = $"Página {paged.PageNumber} de {paged.TotalPages} (Total: {paged.TotalCount})";
            if (btnPaginaAnterior != null) btnPaginaAnterior.IsEnabled = paged.HasPreviousPage;
            if (btnPaginaSiguiente != null) btnPaginaSiguiente.IsEnabled = paged.HasNextPage;
            AplicarFiltro();
        }

        public void AplicarFiltro()
        {
            if (txtPagoBuscar == null || txtPagoBuscarDni == null || dgvPresupuestos == null) return;

            string search = txtPagoBuscar.Text?.Trim().ToLower() ?? string.Empty;
            string searchDni = txtPagoBuscarDni.Text?.Trim().ToLower() ?? string.Empty;

            var filtered = new List<PresupuestoDetalleDto>();
            if (_listadoGeneral != null)
            {
                foreach (var item in _listadoGeneral)
                {
                    if (item == null) continue;
                    bool matchesText = string.IsNullOrEmpty(search) ||
                        (item.Cliente != null && item.Cliente.ToLower().Contains(search)) ||
                        (item.Descripcion != null && item.Descripcion.ToLower().Contains(search)) ||
                        item.Id.ToString().Contains(search);
                    bool matchesDni = string.IsNullOrEmpty(searchDni) ||
                        (item.Dni != null && item.Dni.ToLower().Contains(searchDni));
                    if (matchesText && matchesDni) filtered.Add(item);
                }
            }
            dgvPresupuestos.ItemsSource = filtered;
        }

        public void MostrarAlertas(IEnumerable<PresupuestoDetalleDto> alertas, bool alertasDescartadas)
        {
            if (lstAlertas == null) return;
            int deudasActivas = alertas?.Count() ?? 0;
            lstAlertas.ItemsSource = alertas?.ToList();

            if (deudasActivas > 0)
            {
                if (btnAlertasHeader != null) btnAlertasHeader.Content = $"⚠️ Ver Alertas ({deudasActivas})";
                if (lblAlertaInfo != null) lblAlertaInfo.Text = $"* Se detectaron {deudasActivas} cobro(s) pendiente(s) este mes.";
                if (grpAlertas != null) grpAlertas.Header = "⚠️ Notificaciones del Mes Actual (Avisos de Falta de Pago)";

                if (!alertasDescartadas)
                {
                    if (grpAlertas != null) grpAlertas.Visibility = Visibility.Visible;
                    if (btnAlertasHeader != null) btnAlertasHeader.Visibility = Visibility.Collapsed;
                }
                else
                {
                    if (grpAlertas != null) grpAlertas.Visibility = Visibility.Collapsed;
                    if (btnAlertasHeader != null) btnAlertasHeader.Visibility = Visibility.Visible;
                }
            }
            else
            {
                if (grpAlertas != null) grpAlertas.Visibility = Visibility.Collapsed;
                if (btnAlertasHeader != null) btnAlertasHeader.Visibility = Visibility.Collapsed;
            }
            _alertsDismissed = alertasDescartadas;
        }

        public void LimpiarAlta()
        {
            txtCliNombre?.Clear();
            txtCliContacto?.Clear();
            txtCliDni?.Clear();
            txtPresTratamiento?.Clear();
            txtPresDoctor?.Clear();
            if (cmbPresEstado != null && cmbPresEstado.Items.Count > 0) cmbPresEstado.SelectedIndex = 0;
            if (txtPresValidezDias != null) txtPresValidezDias.Text = "15";
            txtPresDescripcion?.Clear();
            if (txtPresMonto != null) txtPresMonto.Text = "0.00";
            if (cmbPresMes != null && cmbPresMes.Items.Count > 0) cmbPresMes.SelectedIndex = DateTime.Now.Month - 1;
            InicializarFechasAlta();
        }

        public void InicializarFechasAlta()
        {
            if (dpPagoSenaFecha != null) dpPagoSenaFecha.SelectedDate = DateTime.Today;
            if (dpPagoC1Fecha != null) dpPagoC1Fecha.SelectedDate = DateTime.Today.AddDays(30);
            if (dpPagoC2Fecha != null) dpPagoC2Fecha.SelectedDate = DateTime.Today.AddDays(60);
            if (dpPagoC3Fecha != null) dpPagoC3Fecha.SelectedDate = DateTime.Today.AddDays(90);
        }

        public void CargarMesesAlta()
        {
            if (cmbPresMes == null || cmbEditMes == null) return;
            cmbPresMes.Items.Clear();
            cmbEditMes.Items.Clear();
            string[] meses = { "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre" };
            foreach (var mes in meses)
            {
                cmbPresMes.Items.Add(mes);
                cmbEditMes.Items.Add(mes);
            }
            cmbPresMes.SelectedIndex = DateTime.Now.Month - 1;
            cmbEditMes.SelectedIndex = DateTime.Now.Month - 1;

            CargarCombosReporte(meses);
        }

        private void CargarCombosReporte(string[] meses)
        {
            if (cmbReporteMes != null)
            {
                cmbReporteMes.Items.Clear();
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

        public void ConectarAutocompletadoTratamientos()
        {
            if (txtPresTratamiento != null)
                txtPresTratamiento.TratamientoElegido += (_, t) => SugerirMonto(txtPresMonto, t);
            if (txtEditTratamiento != null)
                txtEditTratamiento.TratamientoElegido += (_, t) => SugerirMonto(txtEditMonto, t);
        }

        private static void SugerirMonto(TextBox? campoMonto, Tratamiento tratamiento)
        {
            if (campoMonto == null) return;
            string actual = campoMonto.Text?.Trim() ?? string.Empty;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            bool vacioOCero = string.IsNullOrEmpty(actual) ||
                (decimal.TryParse(actual.Replace(",", "."), System.Globalization.NumberStyles.Any, inv, out decimal m) && m == 0m);
            if (vacioOCero)
                campoMonto.Text = tratamiento.ArancelVigente.ToString("0.##", inv);
        }

        // El encabezado ya no muestra logotipo (solo título + autor); se deja como no-op
        // por si algún caller lo invoca, para no romper la firma pública.
        public void MostrarLogo()
        {
        }

        public CreatePresupuestoUnificadoDto LeerDatosAlta()
        {
            string nombre = txtCliNombre?.Text?.Trim() ?? "";
            string contacto = txtCliContacto?.Text?.Trim() ?? "";
            string dni = txtCliDni?.Text?.Trim() ?? "";
            string descripcion = txtPresDescripcion?.Text?.Trim() ?? "";
            decimal.TryParse(txtPresMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal montoTotal);
            int mesAviso = (cmbPresMes?.SelectedIndex ?? 0) + 1;
            string tratamiento = txtPresTratamiento?.Text?.Trim() ?? "";
            string doctor = txtPresDoctor?.Text?.Trim() ?? "";
            string estado = cmbPresEstado?.Text ?? "";
            int validezDias = 15;
            if (int.TryParse(txtPresValidezDias?.Text?.Trim() ?? "15", out int vDias)) validezDias = vDias;

            var cuotasAInsertar = new List<(string concepto, DateTime? fecha, string montoStr, string modalidad)>
            {
                (txtPagoSenaConcepto?.Text ?? "", dpPagoSenaFecha?.SelectedDate, txtPagoSenaMonto?.Text ?? "0", cmbPagoSenaModalidad?.Text ?? "Efectivo"),
                (txtPagoC1Concepto?.Text ?? "", dpPagoC1Fecha?.SelectedDate, txtPagoC1Monto?.Text ?? "0", cmbPagoC1Modalidad?.Text ?? "Efectivo"),
                (txtPagoC2Concepto?.Text ?? "", dpPagoC2Fecha?.SelectedDate, txtPagoC2Monto?.Text ?? "0", cmbPagoC2Modalidad?.Text ?? "Efectivo"),
                (txtPagoC3Concepto?.Text ?? "", dpPagoC3Fecha?.SelectedDate, txtPagoC3Monto?.Text ?? "0", cmbPagoC3Modalidad?.Text ?? "Efectivo")
            };

            var cuotasDto = new List<CreateCuotaDto>();
            foreach (var item in cuotasAInsertar)
            {
                decimal.TryParse(item.montoStr.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal cMonto);
                cuotasDto.Add(new CreateCuotaDto
                {
                    Concepto = string.IsNullOrEmpty(item.concepto) ? "" : item.concepto,
                    FechaLimite = item.fecha,
                    Monto = cMonto,
                    Modalidad = string.IsNullOrEmpty(item.modalidad) ? "Efectivo" : item.modalidad
                });
            }

            return new CreatePresupuestoUnificadoDto
            {
                Cliente = new CreateClienteDto { Nombre = nombre, Contacto = contacto, Dni = dni },
                Presupuesto = new CreatePresupuestoDto
                {
                    Descripcion = descripcion,
                    MontoTotal = montoTotal,
                    MesAviso = mesAviso,
                    Tratamiento = tratamiento,
                    Estado = estado,
                    Doctor = doctor,
                    ValidezDias = validezDias
                },
                Cuotas = cuotasDto
            };
        }

        public void MostrarTab(int index)
        {
            if (tabForms != null) tabForms.SelectedIndex = index;
        }

        public void MostrarError(string mensaje, string titulo) => MessageBox.Show(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Error);
        public void MostrarAdvertencia(string mensaje, string titulo) => MessageBox.Show(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Warning);
        public void MostrarInfo(string mensaje, string titulo) => MessageBox.Show(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Information);

        // ---------------- IEditorView ----------------

        public void CargarPresupuesto(PresupuestoDto p, ClienteDto? cliente, IEnumerable<CuotaDto> cuotas, decimal saldoRestante)
        {
            try
            {
                _currentEditBudgetId = p.Id;
                _currentEditClienteId = p.IdCliente;

                if (lblEditId != null) lblEditId.Text = $"ID Presupuesto: {_currentEditBudgetId}";
                if (lblEditCliente != null) lblEditCliente.Text = $"Cliente: {cliente?.Nombre ?? ""}";
                if (txtEditDni != null) txtEditDni.Text = cliente?.Dni ?? "";
                _originalEditDni = cliente?.Dni ?? "";
                if (lblEditDniWarning != null) lblEditDniWarning.Visibility = Visibility.Collapsed;

                if (txtEditTratamiento != null) txtEditTratamiento.Text = p.Tratamiento ?? "";
                if (txtEditDoctor != null) txtEditDoctor.Text = p.Doctor ?? "";
                if (txtEditValidezDias != null) txtEditValidezDias.Text = p.ValidezDias.ToString();

                if (cmbEditEstado != null && cmbEditEstado.Items != null)
                {
                    cmbEditEstado.SelectedIndex = -1;
                    if (!string.IsNullOrEmpty(p.Estado))
                    {
                        for (int i = 0; i < cmbEditEstado.Items.Count; i++)
                        {
                            if (cmbEditEstado.Items[i] is ComboBoxItem item && item.Content != null && item.Content.ToString() == p.Estado)
                            {
                                cmbEditEstado.SelectedIndex = i;
                                break;
                            }
                        }
                    }
                    if (cmbEditEstado.SelectedIndex == -1 && cmbEditEstado.Items.Count > 0) cmbEditEstado.SelectedIndex = 0;
                }

                if (txtEditMonto != null) txtEditMonto.Text = p.MontoTotal.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

                if (cmbEditMes != null && cmbEditMes.Items != null)
                {
                    int indexMes = p.MesAviso - 1;
                    if (indexMes >= 0 && indexMes < cmbEditMes.Items.Count) cmbEditMes.SelectedIndex = indexMes;
                    else if (cmbEditMes.Items.Count > 0) cmbEditMes.SelectedIndex = 0;
                }

                if (txtEditDescripcion != null) txtEditDescripcion.Text = p.Descripcion ?? "";

                LimpiarCamposCuotas();
                if (cuotas != null)
                {
                    int idx = 0;
                    foreach (var cuota in cuotas)
                    {
                        if (cuota == null) continue;
                        if (idx == 0)
                        {
                            if (txtEditPagoSenaConcepto != null) txtEditPagoSenaConcepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoSenaFecha != null) dpEditPagoSenaFecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoSenaMonto != null) txtEditPagoSenaMonto.Text = cuota.Monto.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                            UiHelpers.SetComboBoxSelectedText(cmbEditPagoSenaModalidad, cuota.Modalidad);
                        }
                        else if (idx == 1)
                        {
                            if (txtEditPagoC1Concepto != null) txtEditPagoC1Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC1Fecha != null) dpEditPagoC1Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC1Monto != null) txtEditPagoC1Monto.Text = cuota.Monto.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                            UiHelpers.SetComboBoxSelectedText(cmbEditPagoC1Modalidad, cuota.Modalidad);
                        }
                        else if (idx == 2)
                        {
                            if (txtEditPagoC2Concepto != null) txtEditPagoC2Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC2Fecha != null) dpEditPagoC2Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC2Monto != null) txtEditPagoC2Monto.Text = cuota.Monto.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                            UiHelpers.SetComboBoxSelectedText(cmbEditPagoC2Modalidad, cuota.Modalidad);
                        }
                        else if (idx == 3)
                        {
                            if (txtEditPagoC3Concepto != null) txtEditPagoC3Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC3Fecha != null) dpEditPagoC3Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC3Monto != null) txtEditPagoC3Monto.Text = cuota.Monto.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                            UiHelpers.SetComboBoxSelectedText(cmbEditPagoC3Modalidad, cuota.Modalidad);
                        }
                        idx++;
                    }
                }

                if (lblEditSaldoPendiente != null) lblEditSaldoPendiente.Text = $"Saldo Pendiente: {saldoRestante.ToString("C2")}";
                if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0.00";

                MostrarTab(1);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Aviso al cargar detalle del presupuesto: {ex.Message}", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        public void LimpiarCamposCuotas()
        {
            if (txtEditPagoSenaConcepto != null) txtEditPagoSenaConcepto.Text = "Pago Inicial / Seña";
            if (dpEditPagoSenaFecha != null) dpEditPagoSenaFecha.SelectedDate = null;
            if (txtEditPagoSenaMonto != null) txtEditPagoSenaMonto.Text = "0.00";
            if (cmbEditPagoSenaModalidad != null && cmbEditPagoSenaModalidad.Items.Count > 0) cmbEditPagoSenaModalidad.SelectedIndex = 0;

            if (txtEditPagoC1Concepto != null) txtEditPagoC1Concepto.Text = "Cuota 1 (Mes 1)";
            if (dpEditPagoC1Fecha != null) dpEditPagoC1Fecha.SelectedDate = null;
            if (txtEditPagoC1Monto != null) txtEditPagoC1Monto.Text = "0.00";
            if (cmbEditPagoC1Modalidad != null && cmbEditPagoC1Modalidad.Items.Count > 0) cmbEditPagoC1Modalidad.SelectedIndex = 0;

            if (txtEditPagoC2Concepto != null) txtEditPagoC2Concepto.Text = "Cuota 2 (Mes 2)";
            if (dpEditPagoC2Fecha != null) dpEditPagoC2Fecha.SelectedDate = null;
            if (txtEditPagoC2Monto != null) txtEditPagoC2Monto.Text = "0.00";
            if (cmbEditPagoC2Modalidad != null && cmbEditPagoC2Modalidad.Items.Count > 0) cmbEditPagoC2Modalidad.SelectedIndex = 0;

            if (txtEditPagoC3Concepto != null) txtEditPagoC3Concepto.Text = "Cuota 3 (Mes 3)";
            if (dpEditPagoC3Fecha != null) dpEditPagoC3Fecha.SelectedDate = null;
            if (txtEditPagoC3Monto != null) txtEditPagoC3Monto.Text = "0.00";
            if (cmbEditPagoC3Modalidad != null && cmbEditPagoC3Modalidad.Items.Count > 0) cmbEditPagoC3Modalidad.SelectedIndex = 0;
        }

        public void RecargarAnotaciones(IEnumerable<AnotacionDto> notas)
        {
            if (lstEditAnotaciones == null) return;
            lstEditAnotaciones.Items.Clear();
            if (notas != null)
            {
                foreach (var note in notas)
                {
                    if (note != null)
                        lstEditAnotaciones.Items.Add($"[{note.FechaRegistro:dd/MM/yyyy HH:mm}] {note.Texto}");
                }
            }
            if (txtEditNuevaAnotacion != null) txtEditNuevaAnotacion.Clear();
        }

        public void SetDniWarningVisible(bool visible)
        {
            if (lblEditDniWarning != null)
                lblEditDniWarning.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public void LimpiarEditor()
        {
            _currentEditBudgetId = -1;
            _currentEditClienteId = -1;
            _originalEditDni = string.Empty;

            if (lblEditId != null) lblEditId.Text = "ID Presupuesto: -";
            if (lblEditCliente != null) lblEditCliente.Text = "Cliente: -";
            if (txtEditDni != null) txtEditDni.Clear();
            if (lblEditDniWarning != null) lblEditDniWarning.Visibility = Visibility.Collapsed;

            if (txtEditTratamiento != null) txtEditTratamiento.Clear();
            if (txtEditDoctor != null) txtEditDoctor.Clear();
            if (cmbEditEstado != null && cmbEditEstado.Items.Count > 0) cmbEditEstado.SelectedIndex = 0;
            if (txtEditValidezDias != null) txtEditValidezDias.Text = "15";

            if (txtEditMonto != null) txtEditMonto.Text = "0.00";
            if (cmbEditMes != null && cmbEditMes.Items.Count > 0) cmbEditMes.SelectedIndex = DateTime.Now.Month - 1;
            if (txtEditDescripcion != null) txtEditDescripcion.Clear();

            LimpiarCamposCuotas();

            if (lblEditSaldoPendiente != null) lblEditSaldoPendiente.Text = "Saldo Pendiente: $0.00";
            if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0.00";
            if (lstEditAnotaciones != null) lstEditAnotaciones.Items.Clear();
            if (txtEditNuevaAnotacion != null) txtEditNuevaAnotacion.Clear();

            if (dgvPresupuestos != null) dgvPresupuestos.SelectedItem = null;
        }

        public void LimpiarMontoPago()
        {
            if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0.00";
        }

        public UpdatePresupuestoDto LeerDatosEdicion()
        {
            if (_currentEditBudgetId <= 0) return null!;

            string nuevoDni = txtEditDni?.Text?.Trim() ?? "";
            string descripcion = txtEditDescripcion?.Text?.Trim() ?? "";
            decimal.TryParse(txtEditMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal monto);
            int mesAviso = (cmbEditMes?.SelectedIndex ?? 0) + 1;
            bool dniModificado = (nuevoDni != _originalEditDni);
            string tratamiento = txtEditTratamiento?.Text?.Trim() ?? "";
            string doctor = txtEditDoctor?.Text?.Trim() ?? "";
            string estado = cmbEditEstado?.Text ?? "";
            int validezDias = 15;
            if (int.TryParse(txtEditValidezDias?.Text?.Trim() ?? "15", out int vDias)) validezDias = vDias;

            var cuotasAInsertar = new List<(string concepto, DateTime? fecha, string montoStr, string modalidad)>
            {
                (txtEditPagoSenaConcepto?.Text ?? "", dpEditPagoSenaFecha?.SelectedDate, txtEditPagoSenaMonto?.Text ?? "0", cmbEditPagoSenaModalidad?.Text ?? "Efectivo"),
                (txtEditPagoC1Concepto?.Text ?? "", dpEditPagoC1Fecha?.SelectedDate, txtEditPagoC1Monto?.Text ?? "0", cmbEditPagoC1Modalidad?.Text ?? "Efectivo"),
                (txtEditPagoC2Concepto?.Text ?? "", dpEditPagoC2Fecha?.SelectedDate, txtEditPagoC2Monto?.Text ?? "0", cmbEditPagoC2Modalidad?.Text ?? "Efectivo"),
                (txtEditPagoC3Concepto?.Text ?? "", dpEditPagoC3Fecha?.SelectedDate, txtEditPagoC3Monto?.Text ?? "0", cmbEditPagoC3Modalidad?.Text ?? "Efectivo")
            };

            var cuotasDto = new List<CreateCuotaDto>();
            foreach (var item in cuotasAInsertar)
            {
                decimal.TryParse(item.montoStr.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal cMonto);
                cuotasDto.Add(new CreateCuotaDto
                {
                    Concepto = string.IsNullOrEmpty(item.concepto) ? "" : item.concepto,
                    FechaLimite = item.fecha,
                    Monto = cMonto,
                    Modalidad = string.IsNullOrEmpty(item.modalidad) ? "Efectivo" : item.modalidad
                });
            }

            return new UpdatePresupuestoDto
            {
                Id = _currentEditBudgetId,
                IdCliente = _currentEditClienteId,
                NuevoDni = dniModificado ? nuevoDni : null,
                Descripcion = descripcion,
                MontoTotal = monto,
                MesAviso = mesAviso,
                Tratamiento = tratamiento,
                Estado = estado,
                Doctor = doctor,
                ValidezDias = validezDias,
                Cuotas = cuotasDto
            };
        }

        public int EdicionPresupuestoId => _currentEditBudgetId;
        public int EdicionClienteId => _currentEditClienteId;
        public string EdicionDniOriginal => _originalEditDni;
        public string EdicionNuevoDni => txtEditDni?.Text?.Trim() ?? "";
        public decimal EdicionMontoPago
        {
            get
            {
                decimal.TryParse(txtEditPagoMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal m);
                return m;
            }
        }
        public string EdicionNuevaAnotacion => txtEditNuevaAnotacion?.Text?.Trim() ?? "";

        public EditorPdfInput LeerDatosPdf()
        {
            decimal.TryParse(txtEditMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal montoTotal);
            decimal.TryParse(txtEditPagoSenaMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal senaMonto);
            decimal.TryParse(txtEditPagoC1Monto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal c1Monto);
            decimal.TryParse(txtEditPagoC2Monto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal c2Monto);
            decimal.TryParse(txtEditPagoC3Monto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal c3Monto);
            int validezDias = 15;
            if (txtEditValidezDias != null) int.TryParse(txtEditValidezDias.Text.Trim(), out validezDias);

            return new EditorPdfInput
            {
                PresupuestoId = _currentEditBudgetId,
                ClienteId = _currentEditClienteId,
                Descripcion = txtEditDescripcion?.Text?.Trim() ?? "",
                Tratamiento = txtEditTratamiento?.Text?.Trim() ?? "",
                Doctor = txtEditDoctor?.Text?.Trim() ?? "",
                Estado = cmbEditEstado?.Text ?? "",
                ValidezDias = validezDias,
                MontoTotal = montoTotal,
                Cuotas = new List<CuotaDto>
                {
                    new CuotaDto { Concepto = txtEditPagoSenaConcepto?.Text?.Trim() ?? "", FechaLimite = dpEditPagoSenaFecha?.SelectedDate, Monto = senaMonto, Modalidad = cmbEditPagoSenaModalidad?.Text ?? "Efectivo" },
                    new CuotaDto { Concepto = txtEditPagoC1Concepto?.Text?.Trim() ?? "", FechaLimite = dpEditPagoC1Fecha?.SelectedDate, Monto = c1Monto, Modalidad = cmbEditPagoC1Modalidad?.Text ?? "Efectivo" },
                    new CuotaDto { Concepto = txtEditPagoC2Concepto?.Text?.Trim() ?? "", FechaLimite = dpEditPagoC2Fecha?.SelectedDate, Monto = c2Monto, Modalidad = cmbEditPagoC2Modalidad?.Text ?? "Efectivo" },
                    new CuotaDto { Concepto = txtEditPagoC3Concepto?.Text?.Trim() ?? "", FechaLimite = dpEditPagoC3Fecha?.SelectedDate, Monto = c3Monto, Modalidad = cmbEditPagoC3Modalidad?.Text ?? "Efectivo" }
                }
            };
        }

        public string? MostrarSaveFileDialog(string nombreSugerido)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "Archivo PDF (*.pdf)|*.pdf",
                FileName = nombreSugerido,
                Title = "Guardar Presupuesto como PDF"
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        public void AbrirArchivo(string path)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true };
                System.Diagnostics.Process.Start(psi);
            }
            catch { /* el usuario cierra el diálogo o no hay visor; no es crítico */ }
        }

        public bool Confirmar(string mensaje, string titulo, bool peligroso = false)
        {
            var result = MessageBox.Show(mensaje, titulo, MessageBoxButton.YesNo,
                peligroso ? MessageBoxImage.Stop : MessageBoxImage.Warning, MessageBoxResult.No);
            return result == MessageBoxResult.Yes;
        }

        // ===================================================================
        //  Reportes de Ingresos (pantalla)
        // ===================================================================

        private void BtnReportesIngresos_Click(object sender, RoutedEventArgs e)
        {
            MostrarTab(2);
            _ = CargarReporteIngresosAsync();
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
                MostrarAdvertencia(result.Message ?? "No se pudo generar el reporte.", "Reporte de Ingresos");
                return;
            }

            var ingresos = result.Data.ToList();
            if (dgvReporteIngresos != null)
                dgvReporteIngresos.ItemsSource = ingresos;

            decimal total = ingresos.Sum(i => i.MontoPagado);
            if (lblReporteTotal != null)
                lblReporteTotal.Text = total.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("es-AR"));
        }
    }
}
