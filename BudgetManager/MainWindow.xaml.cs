using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using BudgetManager.Controllers;
using BudgetManager.Models.Catalogos;
using BudgetManager.Models.DTOs;

namespace BudgetManager
{
    /// <summary>
    /// Lógica de interacción para MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly ClienteController _clienteController;
        private readonly PresupuestoController _presupuestoController;
        private readonly PagoController _pagoController;
        private readonly AnotacionController _anotacionController;

        private int _currentEditClienteId = -1;
        private int _currentEditBudgetId = -1;
        private string _originalEditDni = string.Empty;
        private bool _alertsDismissed = false;

        // Estado de Paginación en UI
        private int _currentPage = 1;
        private int _pageSize = 10;
        private int _totalPages = 1;

        // Lista local de presupuestos de la página actual para filtrado en memoria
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

            InitializeComponent();

            this.Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            CargarMeses();
            InicializarFechasPlanPagos();
            ConectarAutocompletadoTratamientos();
            await RefrescarTodo();
            CargarLogotipo();
        }

        /// <summary>
        /// Al elegir una prestación del nomenclador, sugiere su arancel como monto
        /// si el campo está vacío o en cero (nunca pisa un monto ya cargado a mano).
        /// </summary>
        private void ConectarAutocompletadoTratamientos()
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
                (decimal.TryParse(actual.Replace(",", "."),
                                  System.Globalization.NumberStyles.Any, inv, out decimal m) && m == 0m);

            if (vacioOCero)
                campoMonto.Text = tratamiento.Arancel.ToString("0.##", inv);
        }

        private void InicializarFechasPlanPagos()
        {
            if (dpPagoSenaFecha != null) dpPagoSenaFecha.SelectedDate = DateTime.Today;
            if (dpPagoC1Fecha != null) dpPagoC1Fecha.SelectedDate = DateTime.Today.AddDays(30);
            if (dpPagoC2Fecha != null) dpPagoC2Fecha.SelectedDate = DateTime.Today.AddDays(60);
            if (dpPagoC3Fecha != null) dpPagoC3Fecha.SelectedDate = DateTime.Today.AddDays(90);
        }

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

        /// <summary>
        /// Llena los ComboBox de meses.
        /// </summary>
        private void CargarMeses()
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
        }

        /// <summary>
        /// Busca y carga el archivo de imagen del logotipo en el control Image.
        /// </summary>
        private void CargarLogotipo()
        {
            if (imgLogo == null || txtLogoFallback == null) return;

            try
            {
                string logoPath = BuscarLogoPath();
                if (System.IO.File.Exists(logoPath))
                {
                    imgLogo.Source = new System.Windows.Media.Imaging.BitmapImage(new Uri(logoPath));
                    txtLogoFallback.Visibility = Visibility.Collapsed;
                }
                else
                {
                    txtLogoFallback.Visibility = Visibility.Visible;
                }
            }
            catch
            {
                txtLogoFallback.Visibility = Visibility.Visible;
            }
        }

        private string BuscarLogoPath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            while (!string.IsNullOrEmpty(baseDir))
            {
                string path = System.IO.Path.Combine(baseDir, "imagenes", "logo_nuevo_sin_fondo.png");
                if (System.IO.File.Exists(path))
                {
                    return path;
                }
                string? parentDir = System.IO.Directory.GetParent(baseDir)?.FullName;
                if (parentDir == baseDir) break;
                baseDir = parentDir ?? string.Empty;
            }
            return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "imagenes", "logo_nuevo_sin_fondo.png");
        }

        /// <summary>
        /// Refresca los datos en las grillas y listas de la aplicación.
        /// </summary>
        private async Task RefrescarTodo()
        {
            await CargarListadoGrid();
            await EjecutarAlertaOnLoad();
        }

        /// <summary>
        /// Carga la página actual de presupuestos utilizando el controlador paginado.
        /// </summary>
        private async Task CargarListadoGrid()
        {
            if (_presupuestoController == null) return;

            var result = await _presupuestoController.GetDetallesPagedAsync(_currentPage, _pageSize);
            if (result != null && result.Success && result.Data != null)
            {
                var paged = result.Data;
                _listadoGeneral = paged.Items ?? new List<PresupuestoDetalleDto>();
                _totalPages = paged.TotalPages > 0 ? paged.TotalPages : 1;

                if (lblInfoPaginacion != null)
                    lblInfoPaginacion.Text = $"Página {paged.PageNumber} de {_totalPages} (Total: {paged.TotalCount})";

                if (btnPaginaAnterior != null)
                    btnPaginaAnterior.IsEnabled = paged.HasPreviousPage;

                if (btnPaginaSiguiente != null)
                    btnPaginaSiguiente.IsEnabled = paged.HasNextPage;

                AplicarFiltroPresupuestos();
            }
            else
            {
                if (result != null && !string.IsNullOrEmpty(result.Message))
                    MessageBox.Show($"Error al cargar listado: {result.Message}", "Error de Sistema", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Filtra de forma nulo-segura los presupuestos cargados en memoria y los enlaza a la grilla.
        /// </summary>
        private void AplicarFiltroPresupuestos()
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

                    if (matchesText && matchesDni)
                    {
                        filtered.Add(item);
                    }
                }
            }

            dgvPresupuestos.ItemsSource = filtered;
        }

        /// <summary>
        /// Evento al hacer clic en el botón de página anterior.
        /// </summary>
        private async void BtnPaginaAnterior_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPage > 1)
            {
                _currentPage--;
                await CargarListadoGrid();
            }
        }

        /// <summary>
        /// Evento al hacer clic en el botón de página siguiente.
        /// </summary>
        private async void BtnPaginaSiguiente_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPage < _totalPages)
            {
                _currentPage++;
                await CargarListadoGrid();
            }
        }

        /// <summary>
        /// Evento al cambiar la cantidad de filas por página en el ComboBox.
        /// </summary>
        private async void CmbPageSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbPageSize?.SelectedItem is ComboBoxItem item && int.TryParse(item.Content?.ToString(), out int newSize))
            {
                if (newSize != _pageSize)
                {
                    _pageSize = newSize;
                    _currentPage = 1;
                    await CargarListadoGrid();
                }
            }
        }

        /// <summary>
        /// Ejecuta y carga alertas de cobros pendientes para el mes en curso.
        /// </summary>
        private async Task EjecutarAlertaOnLoad()
        {
            if (_presupuestoController == null || lstAlertas == null) return;

            var result = await _presupuestoController.GetAlertasMesActualAsync();
            if (!result.Success || result.Data == null)
            {
                if (result != null && !string.IsNullOrEmpty(result.Message))
                    MessageBox.Show($"Error al cargar alertas de deudores: {result.Message}", "Error de Sistema", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var listaAlertas = new List<PresupuestoDetalleDto>();
            foreach (var a in result.Data)
            {
                if (a != null && a.SaldoRestante > 0.01m)
                {
                    listaAlertas.Add(a);
                }
            }

            lstAlertas.ItemsSource = listaAlertas;

            int deudasActivas = listaAlertas.Count;

            if (deudasActivas > 0)
            {
                if (btnAlertasHeader != null) btnAlertasHeader.Content = $"⚠️ Ver Alertas ({deudasActivas})";
                if (lblAlertaInfo != null) lblAlertaInfo.Text = $"* Se detectaron {deudasActivas} cobro(s) pendiente(s) este mes.";
                if (grpAlertas != null) grpAlertas.Header = "⚠️ Notificaciones del Mes Actual (Avisos de Falta de Pago)";
                
                if (!_alertsDismissed)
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
        }

        /// <summary>
        /// Controla la entrada de caracteres en los inputs numéricos.
        /// </summary>
        private void DecimalTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            var regex = new System.Text.RegularExpressions.Regex("^[0-9.,]+$");
            e.Handled = !regex.IsMatch(e.Text);
        }

        private void TxtPagoBuscar_TextChanged(object sender, TextChangedEventArgs e)
        {
            AplicarFiltroPresupuestos();
        }

        private void BtnVerAlertas_Click(object sender, RoutedEventArgs e)
        {
            _alertsDismissed = false;
            if (grpAlertas != null) grpAlertas.Visibility = Visibility.Visible;
            if (btnAlertasHeader != null) btnAlertasHeader.Visibility = Visibility.Collapsed;
        }

        private void BtnAceptarAlerta_Click(object sender, RoutedEventArgs e)
        {
            _alertsDismissed = true;
            if (grpAlertas != null) grpAlertas.Visibility = Visibility.Collapsed;
            if (lstAlertas != null && lstAlertas.ItemsSource is List<PresupuestoDetalleDto> list && list.Count > 0)
            {
                if (btnAlertasHeader != null) btnAlertasHeader.Visibility = Visibility.Visible;
            }
        }

        /// <summary>
        /// Guarda un nuevo cliente y presupuesto de manera atómica (unificada) a través del Controlador.
        /// </summary>
        private async void BtnGuardarUnificado_Click(object sender, RoutedEventArgs e)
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
            if (int.TryParse(txtPresValidezDias?.Text?.Trim() ?? "15", out int vDias))
            {
                validezDias = vDias;
            }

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

            var dto = new CreatePresupuestoUnificadoDto
            {
                Cliente = new CreateClienteDto
                {
                    Nombre = nombre,
                    Contacto = contacto,
                    Dni = dni
                },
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

            var result = await _presupuestoController.GuardarUnificadoAsync(dto);
            if (!result.Success)
            {
                string mensajeError = result.Errors.Count > 0 
                    ? string.Join("\n• ", result.Errors.Prepend(result.Message))
                    : result.Message;
                MessageBox.Show(mensajeError, "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Limpiar campos del formulario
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
            InicializarFechasPlanPagos();

            await RefrescarTodo();

            MessageBox.Show(result.Message, "Éxito de Registro", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void DgvPresupuestos_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (dgvPresupuestos == null) return;
                if (dgvPresupuestos.SelectedItem is PresupuestoDetalleDto selected && selected != null && selected.Id > 0)
                {
                    CargarPresupuestoEnEditor(selected.Id);
                }
            }
            catch (Exception)
            {
                // Manejo de seguridad para evitar cuelgues si no hay fila seleccionada
            }
        }

        private void BtnAlertaCobrar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int id)
            {
                CargarPresupuestoEnEditor(id);
            }
        }

        /// <summary>
        /// Carga los datos del presupuesto en el panel de edición consumiendo los controladores con protección completa contra excepciones nulas.
        /// </summary>
        private async void CargarPresupuestoEnEditor(int id)
        {
            try
            {
                if (id <= 0 || _presupuestoController == null || _clienteController == null) return;

                var pRes = await _presupuestoController.GetByIdAsync(id);
                if (pRes == null || !pRes.Success || pRes.Data == null)
                {
                    if (pRes != null && !string.IsNullOrEmpty(pRes.Message))
                        MessageBox.Show($"Error al cargar presupuesto: {pRes.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                var p = pRes.Data;
                var cliRes = await _clienteController.GetByIdAsync(p.IdCliente);
                var cliente = cliRes?.Data;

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

                // Seleccionar Estado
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
                    if (indexMes >= 0 && indexMes < cmbEditMes.Items.Count)
                    {
                        cmbEditMes.SelectedIndex = indexMes;
                    }
                    else if (cmbEditMes.Items.Count > 0)
                    {
                        cmbEditMes.SelectedIndex = 0;
                    }
                }

                if (txtEditDescripcion != null) txtEditDescripcion.Text = p.Descripcion ?? "";

                // Cargar Cuotas desde el controlador
                var cuotasRes = await _presupuestoController.ObtenerCuotasPorPresupuestoIdAsync(id);
                LimpiarCamposCuotasEdit();
                if (cuotasRes != null && cuotasRes.Success && cuotasRes.Data != null)
                {
                    int idx = 0;
                    foreach (var cuota in cuotasRes.Data)
                    {
                        if (cuota == null) continue;
                        if (idx == 0)
                        {
                            if (txtEditPagoSenaConcepto != null) txtEditPagoSenaConcepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoSenaFecha != null) dpEditPagoSenaFecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoSenaMonto != null) txtEditPagoSenaMonto.Text = cuota.Monto.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                            SetComboBoxSelectedText(cmbEditPagoSenaModalidad, cuota.Modalidad);
                        }
                        else if (idx == 1)
                        {
                            if (txtEditPagoC1Concepto != null) txtEditPagoC1Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC1Fecha != null) dpEditPagoC1Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC1Monto != null) txtEditPagoC1Monto.Text = cuota.Monto.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                            SetComboBoxSelectedText(cmbEditPagoC1Modalidad, cuota.Modalidad);
                        }
                        else if (idx == 2)
                        {
                            if (txtEditPagoC2Concepto != null) txtEditPagoC2Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC2Fecha != null) dpEditPagoC2Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC2Monto != null) txtEditPagoC2Monto.Text = cuota.Monto.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                            SetComboBoxSelectedText(cmbEditPagoC2Modalidad, cuota.Modalidad);
                        }
                        else if (idx == 3)
                        {
                            if (txtEditPagoC3Concepto != null) txtEditPagoC3Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC3Fecha != null) dpEditPagoC3Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC3Monto != null) txtEditPagoC3Monto.Text = cuota.Monto.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                            SetComboBoxSelectedText(cmbEditPagoC3Modalidad, cuota.Modalidad);
                        }
                        idx++;
                    }
                }

                // Cargar Saldo desde el controlador
                var saldoRes = await _presupuestoController.ObtenerSaldoRestanteAsync(id);
                decimal saldoRestante = (saldoRes != null && saldoRes.Success) ? saldoRes.Data : 0;
                if (lblEditSaldoPendiente != null) lblEditSaldoPendiente.Text = $"Saldo Pendiente: {saldoRestante.ToString("C2")}";
                if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0.00";

                // Cargar anotaciones
                await RecargarAnotaciones();

                if (tabForms != null) tabForms.SelectedIndex = 1;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Aviso al cargar detalle del presupuesto: {ex.Message}", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void LimpiarCamposCuotasEdit()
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

        private void SetComboBoxSelectedText(ComboBox? cmb, string? text)
        {
            if (cmb == null || cmb.Items == null) return;
            cmb.SelectedIndex = -1;
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                if (cmb.Items[i] is ComboBoxItem item && item.Content != null && item.Content.ToString() == text)
                {
                    cmb.SelectedIndex = i;
                    break;
                }
            }
            if (cmb.SelectedIndex == -1 && cmb.Items.Count > 0) cmb.SelectedIndex = 0;
        }

        private async Task RecargarAnotaciones()
        {
            if (_currentEditClienteId <= 0 || _anotacionController == null || lstEditAnotaciones == null) return;

            var res = await _anotacionController.GetByClienteIdAsync(_currentEditClienteId);
            lstEditAnotaciones.Items.Clear();
            if (res != null && res.Success && res.Data != null)
            {
                foreach (var note in res.Data)
                {
                    if (note != null)
                        lstEditAnotaciones.Items.Add($"[{note.FechaRegistro:dd/MM/yyyy HH:mm}] {note.Texto}");
                }
            }
            if (txtEditNuevaAnotacion != null) txtEditNuevaAnotacion.Clear();
        }

        private void TxtEditDni_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (lblEditDniWarning == null || txtEditDni == null) return;
            lblEditDniWarning.Visibility = (txtEditDni.Text?.Trim() != (_originalEditDni ?? string.Empty)) ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// Guarda las ediciones realizadas sobre el presupuesto seleccionado mediante el PresupuestoController.
        /// </summary>
        private async void BtnGuardarEdicion_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEditBudgetId <= 0 || _presupuestoController == null) return;

            string nuevoDni = txtEditDni?.Text?.Trim() ?? "";
            string descripcion = txtEditDescripcion?.Text?.Trim() ?? "";
            decimal.TryParse(txtEditMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal monto);

            int mesAviso = (cmbEditMes?.SelectedIndex ?? 0) + 1;

            bool dniModificado = (nuevoDni != _originalEditDni);
            if (dniModificado)
            {
                var confirmDni = MessageBox.Show(
                    $"Está a punto de modificar el DNI de este cliente de '{_originalEditDni}' a '{nuevoDni}'.\n¿Está seguro de proceder?",
                    "Aviso de Cambio de DNI",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No
                );

                if (confirmDni != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            string tratamiento = txtEditTratamiento?.Text?.Trim() ?? "";
            string doctor = txtEditDoctor?.Text?.Trim() ?? "";
            string estado = cmbEditEstado?.Text ?? "";
            int validezDias = 15;
            if (int.TryParse(txtEditValidezDias?.Text?.Trim() ?? "15", out int vDias))
            {
                validezDias = vDias;
            }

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

            var dto = new UpdatePresupuestoDto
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

            var result = await _presupuestoController.ActualizarUnificadoAsync(dto);
            if (result == null || !result.Success)
            {
                string mensajeError = (result != null && result.Errors.Count > 0)
                    ? string.Join("\n• ", result.Errors.Prepend(result.Message))
                    : (result?.Message ?? "Error al actualizar presupuesto.");
                MessageBox.Show(mensajeError, "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            LimpiarEditor();
            await RefrescarTodo();

            if (tabForms != null) tabForms.SelectedIndex = 0;
            MessageBox.Show(result.Message, "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnCancelarEdicion_Click(object sender, RoutedEventArgs e)
        {
            LimpiarEditor();
            if (tabForms != null) tabForms.SelectedIndex = 0;
        }

        private void LimpiarEditor()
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

            LimpiarCamposCuotasEdit();

            if (lblEditSaldoPendiente != null) lblEditSaldoPendiente.Text = "Saldo Pendiente: $0.00";
            if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0.00";
            if (lstEditAnotaciones != null) lstEditAnotaciones.Items.Clear();
            if (txtEditNuevaAnotacion != null) txtEditNuevaAnotacion.Clear();

            if (dgvPresupuestos != null) dgvPresupuestos.SelectedItem = null;
        }

        /// <summary>
        /// Elimina al cliente seleccionado en cascada mediante ClienteController.
        /// </summary>
        private async void BtnEliminarCliente_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEditClienteId <= 0 || _clienteController == null) return;

            var result1 = MessageBox.Show(
                "¿Está absolutamente seguro de que desea eliminar a este cliente?\n\nAl hacerlo se desactivarán todos sus presupuestos y pagos.",
                "Confirmar Eliminación (Paso 1 de 2)",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No
            );

            if (result1 == MessageBoxResult.Yes)
            {
                var result2 = MessageBox.Show(
                    "Esta acción desactivará permanentemente al cliente de las pantallas.\n¿Desea continuar?",
                    "CONFIRMACIÓN FINAL (Paso 2 de 2)",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Stop,
                    MessageBoxResult.No
                );

                if (result2 == MessageBoxResult.Yes)
                {
                    var res = await _clienteController.EliminarClienteCascadaAsync(_currentEditClienteId);
                    if (res != null && res.Success)
                    {
                        LimpiarEditor();
                        await RefrescarTodo();
                        if (tabForms != null) tabForms.SelectedIndex = 0;
                        MessageBox.Show(res.Message, "Eliminado", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show($"Error al eliminar cliente: {res?.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        /// <summary>
        /// Registra un pago desde el editor del presupuesto a través del PagoController.
        /// </summary>
        private async void BtnEditRegistrarPago_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEditBudgetId <= 0 || _pagoController == null) return;

            decimal.TryParse(txtEditPagoMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal montoPagado);

            var dto = new CreatePagoDto
            {
                IdPresupuesto = _currentEditBudgetId,
                MontoPagado = montoPagado,
                FechaPago = DateTime.Now
            };

            var res = await _pagoController.RegistrarPagoAsync(dto);
            if (res == null || !res.Success)
            {
                string mensajeError = (res != null && res.Errors.Count > 0)
                    ? string.Join("\n• ", res.Errors.Prepend(res.Message))
                    : (res?.Message ?? "Error al registrar el pago.");
                MessageBox.Show(mensajeError, "Validación / Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0.00";
            await RefrescarTodo();

            // Recargar editor
            CargarPresupuestoEnEditor(_currentEditBudgetId);

            MessageBox.Show(res.Message, "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>
        /// Agrega una anotación al cliente desde el panel de edición a través del AnotacionController.
        /// </summary>
        private async void BtnEditAgregarAnotacion_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEditClienteId <= 0 || _anotacionController == null) return;

            string texto = txtEditNuevaAnotacion?.Text?.Trim() ?? "";

            var dto = new CreateAnotacionDto
            {
                IdCliente = _currentEditClienteId,
                Texto = texto,
                FechaRegistro = DateTime.Now
            };

            var res = await _anotacionController.AgregarAnotacionAsync(dto);
            if (res == null || !res.Success)
            {
                string mensajeError = (res != null && res.Errors.Count > 0)
                    ? string.Join("\n• ", res.Errors.Prepend(res.Message))
                    : (res?.Message ?? "Error al agregar anotación.");
                MessageBox.Show(mensajeError, "Validación / Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            await RecargarAnotaciones();

            MessageBox.Show(res.Message, "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>
        /// Evento del botón "Exportar Presupuesto" que recolecta los datos y ejecuta la generación.
        /// </summary>
        private async void BtnExportarPdf_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEditBudgetId <= 0 || _currentEditClienteId <= 0 || _clienteController == null)
            {
                MessageBox.Show("Por favor, seleccione un presupuesto activo para exportar.", "Advertencia", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var cliRes = await _clienteController.GetByIdAsync(_currentEditClienteId);
                if (cliRes == null || !cliRes.Success || cliRes.Data == null)
                {
                    MessageBox.Show("No se encontró el cliente asociado al presupuesto.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                var cliente = cliRes.Data;

                string clienteNombre = cliente.Nombre;
                string clienteContacto = cliente.Contacto;
                string descripcion = txtEditDescripcion?.Text?.Trim() ?? "";
                string tratamiento = txtEditTratamiento?.Text?.Trim() ?? "";
                string doctor = txtEditDoctor?.Text?.Trim() ?? "";
                string estado = cmbEditEstado?.Text ?? "";
                
                int validezDias = 15;
                if (txtEditValidezDias != null) int.TryParse(txtEditValidezDias.Text.Trim(), out validezDias);

                if (string.IsNullOrEmpty(descripcion))
                {
                    MessageBox.Show("Por favor, complete la descripción del trabajo antes de exportar.", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!decimal.TryParse(txtEditMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal montoTotal) || montoTotal <= 0)
                {
                    MessageBox.Show("El monto total del presupuesto debe ser mayor a 0.", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                decimal.TryParse(txtEditPagoSenaMonto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal senaMonto);
                decimal.TryParse(txtEditPagoC1Monto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal c1Monto);
                decimal.TryParse(txtEditPagoC2Monto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal c2Monto);
                decimal.TryParse(txtEditPagoC3Monto?.Text?.Replace(",", ".") ?? "0", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal c3Monto);

                var cuotas = new List<CuotaDto>
                {
                    new CuotaDto { Concepto = txtEditPagoSenaConcepto?.Text?.Trim() ?? "", FechaLimite = dpEditPagoSenaFecha?.SelectedDate, Monto = senaMonto, Modalidad = cmbEditPagoSenaModalidad?.Text ?? "Efectivo" },
                    new CuotaDto { Concepto = txtEditPagoC1Concepto?.Text?.Trim() ?? "", FechaLimite = dpEditPagoC1Fecha?.SelectedDate, Monto = c1Monto, Modalidad = cmbEditPagoC1Modalidad?.Text ?? "Efectivo" },
                    new CuotaDto { Concepto = txtEditPagoC2Concepto?.Text?.Trim() ?? "", FechaLimite = dpEditPagoC2Fecha?.SelectedDate, Monto = c2Monto, Modalidad = cmbEditPagoC2Modalidad?.Text ?? "Efectivo" },
                    new CuotaDto { Concepto = txtEditPagoC3Concepto?.Text?.Trim() ?? "", FechaLimite = dpEditPagoC3Fecha?.SelectedDate, Monto = c3Monto, Modalidad = cmbEditPagoC3Modalidad?.Text ?? "Efectivo" }
                };

                var saveFileDialog = new SaveFileDialog
                {
                    Filter = "Archivo PDF (*.pdf)|*.pdf",
                    FileName = $"Presupuesto_{clienteNombre.Replace(" ", "_")}.pdf",
                    Title = "Guardar Presupuesto como PDF"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    string filePath = saveFileDialog.FileName;

                    PresupuestoPdfGenerator.GenerarPdf(filePath, clienteNombre, clienteContacto, tratamiento, doctor, estado, validezDias, descripcion, montoTotal, cuotas);

                    var processInfo = new ProcessStartInfo
                    {
                        FileName = filePath,
                        UseShellExecute = true
                    };
                    Process.Start(processInfo);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al exportar el presupuesto a PDF: {ex.Message}", "Error de Exportación", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
