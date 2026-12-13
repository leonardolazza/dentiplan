using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using BudgetManager.Controllers;
using BudgetManager.Coordinadores;
using BudgetManager.Helpers;
using BudgetManager.Models.Catalogos;
using BudgetManager.Models.DTOs;
using BudgetManager.Services;
using BudgetManager.Services.Interfaces;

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
        private readonly IBackupService _backupService;

        private readonly PresupuestoCoordinator _presupuestoCoordinator;
        private readonly EditorCoordinator _editorCoordinator;

        // --- Estado de edición (lo mantiene la vista; lo lee el EditorCoordinator) ---
        private int _currentEditClienteId = -1;
        private int _currentEditBudgetId = -1;
        private string _originalEditNombre = string.Empty;
        private string _originalEditContacto = string.Empty;
        private string _originalEditDni = string.Empty;
        private bool _cerrandoPorBackup = false;

        // Lista local de la página actual para filtrado en memoria
        private IEnumerable<PresupuestoDetalleDto> _listadoGeneral = new List<PresupuestoDetalleDto>();

        public MainWindow(
            ClienteController clienteController,
            PresupuestoController presupuestoController,
            PagoController pagoController,
            AnotacionController anotacionController,
            IBackupService backupService)
        {
            _clienteController = clienteController;
            _presupuestoController = presupuestoController;
            _pagoController = pagoController;
            _anotacionController = anotacionController;
            _backupService = backupService;

            _presupuestoCoordinator = new PresupuestoCoordinator(_presupuestoController, this, _clienteController, _pagoController);
            _editorCoordinator = new EditorCoordinator(
                _presupuestoController, _clienteController, _pagoController,
                _anotacionController, this, _presupuestoCoordinator);

            InitializeComponent();

            // Mostrar la versión del ensamblado en el encabezado (ej. "v1.0.0").
            try
            {
                var version = System.Reflection.Assembly.GetExecutingAssembly()
                    .GetName().Version;
                if (version != null)
                {
                    var v = $"v{version.Major}.{version.Minor}.{version.Build}";
                    txtVersion.Text = v;
                    this.Title = $"DentiPlan {v}";
                }
            }
            catch
            {
                // Si no se puede leer la versión, se deja el texto vacío.
            }
            this.Loaded += MainWindow_Loaded;
            this.Closing += MainWindow_Closing;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await Helpers.SafeAsync.RunAsync(() => _presupuestoCoordinator.CargarInicialAsync());

            // Backup automático: uno al abrir (si el último tiene más de 4 h) y después se revisa
            // cada 15 minutos. Así hay copia aunque la PC se apague sin cerrar la app.
            ActualizarSaludo();
            ActualizarIndicadorBackup();
            await EjecutarBackupAutomaticoAsync();
            _timerBackup = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
            _timerBackup.Tick += async (_, _) =>
            {
                ActualizarSaludo(); // si la app queda abierta pasada la medianoche
                await EjecutarBackupAutomaticoAsync();
            };
            _timerBackup.Start();
        }

        private System.Windows.Threading.DispatcherTimer? _timerBackup;
        private bool _backupAutomaticoEnCurso;

        /// <summary>
        /// Corre el backup automático fuera del hilo de la UI (copiar la base puede tardar) y
        /// actualiza el indicador. Un fallo no interrumpe el trabajo: queda en el log y en el menú.
        /// </summary>
        private async Task EjecutarBackupAutomaticoAsync()
        {
            if (_backupAutomaticoEnCurso || _cerrandoPorBackup) return;
            _backupAutomaticoEnCurso = true;
            try
            {
                var res = await Task.Run(() => _backupService.BackupAutomaticoSiCorrespondeAsync(
                    Services.Implementations.BackupService.IntervaloAutomatico));
                if (res.Success)
                {
                    if (res.Data)
                        System.Diagnostics.Debug.WriteLine($"[BackupAutomatico] {res.Message}");
                    ActualizarIndicadorBackup();
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[BackupAutomatico] Falló: {res.Message}");
                    try { GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(new Exception(res.Message), "BackupAutomatico"); } catch { }
                    ActualizarIndicadorBackup(res.Message);
                }
            }
            catch (Exception ex)
            {
                try { GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, "BackupAutomatico"); } catch { }
                ActualizarIndicadorBackup(ex.Message);
            }
            finally
            {
                _backupAutomaticoEnCurso = false;
            }
        }

        /// <summary>
        /// Muestra en el menú Backup y en el tooltip del botón cuándo fue el último backup.
        /// Si el último intento automático falló, lo dice ahí (sin cartel que interrumpa).
        /// </summary>
        private void ActualizarIndicadorBackup(string? error = null)
        {
            var ultimo = _backupService.ObtenerFechaUltimoBackup();
            string cuando = UiHelpers.TextoUltimoBackup(ultimo, DateTime.Now);
            string texto = "Último backup: " + cuando;
            if (error != null) texto += "  ⚠ el último intento automático falló";
            if (menuUltimoBackup != null) menuUltimoBackup.Header = "🕒 " + texto;

            // Verde: reciente. Amarillo: más de 24 h. Rojo: falló o nunca se hizo.
            var estado = UiHelpers.EstadoBackup(ultimo, DateTime.Now, error != null);
            var (fondo, borde, letra) = estado switch
            {
                EstadoIndicador.Ok => ("#ecfdf5", "#6ee7b7", "#047857"),
                EstadoIndicador.Atencion => ("#fffbeb", "#fcd34d", "#b45309"),
                _ => ("#fef2f2", "#fca5a5", "#b91c1c")
            };
            if (bdrBackupEstado != null)
            {
                bdrBackupEstado.Background = (Brush)new BrushConverter().ConvertFrom(fondo)!;
                bdrBackupEstado.BorderBrush = (Brush)new BrushConverter().ConvertFrom(borde)!;
                bdrBackupEstado.ToolTip = (error == null ? texto : $"{texto}\n{error}") + "\nClic para ver las opciones de backup.";
            }
            if (lblBackupEstado != null)
            {
                lblBackupEstado.Text = "● Backup: " + cuando;
                lblBackupEstado.Foreground = (Brush)new BrushConverter().ConvertFrom(letra)!;
            }
        }

        private void ActualizarSaludo()
        {
            if (lblFechaHoy != null) lblFechaHoy.Text = UiHelpers.TextoFechaLarga(DateTime.Today);
        }

        // ===================================================================
        //  Eventos del XAML -> delegan a los coordinadores (o a lógica de vista)
        // ===================================================================

        private void TxtPresMonto_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtPresMonto == null || txtPagoSenaMonto == null || txtPagoC1Monto == null || txtPagoC2Monto == null || txtPagoC3Monto == null) return;

            string text = txtPresMonto.Text?.Trim() ?? "";
            if (Helpers.DecimalExtensions.ParseMonto(text) is decimal total && total > 0)
            {
                decimal sena = Math.Round(total * 0.40m, 2);
                decimal cuota = Math.Round(total * 0.20m, 2);
                decimal cuota3 = total - (sena + cuota + cuota);

                txtPagoSenaMonto.Text = Helpers.DecimalExtensions.FormatMonto(sena);
                txtPagoC1Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota);
                txtPagoC2Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota);
                txtPagoC3Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota3);
            }
            else
            {
                txtPagoSenaMonto.Text = "0,00";
                txtPagoC1Monto.Text = "0,00";
                txtPagoC2Monto.Text = "0,00";
                txtPagoC3Monto.Text = "0,00";
            }
        }

        private void TxtPagoBuscar_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltro();

        private void CmbOrdenClientes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_presupuestoCoordinator == null || cmbOrdenClientes == null) return;
            var orden = cmbOrdenClientes.SelectedIndex switch
            {
                1 => OrdenClientes.AlfabeticoAsc,
                2 => OrdenClientes.AlfabeticoDesc,
                _ => OrdenClientes.Recientes
            };
            _presupuestoCoordinator.CambiarOrden(orden);
        }

        private async void BtnPaginaAnterior_Click(object sender, RoutedEventArgs e) => await Helpers.SafeAsync.RunAsync(() => _presupuestoCoordinator.IrPaginaAnteriorAsync());
        private async void BtnPaginaSiguiente_Click(object sender, RoutedEventArgs e) => await Helpers.SafeAsync.RunAsync(() => _presupuestoCoordinator.IrPaginaSiguienteAsync());

        private async void CmbPageSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbPageSize?.SelectedItem is ComboBoxItem item && int.TryParse(item.Content?.ToString(), out int newSize))
                await Helpers.SafeAsync.RunAsync(() => _presupuestoCoordinator.CambiarTamanoPaginaAsync(newSize));
        }

        private async void BtnHistoriaPaciente_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEditClienteId <= 0)
            {
                MessageBox.Show("Seleccione un presupuesto para cargar la edición del paciente.", "Historia del paciente", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                FileName = $"Historia_Paciente_{_currentEditClienteId}.pdf",
                Filter = "Documento PDF (*.pdf)|*.pdf",
                Title = "Guardar historia del paciente"
            };
            if (sfd.ShowDialog() != true) return;

            try
            {
                var cliente = await _clienteController.GetByIdAsync(_currentEditClienteId);
                var presus = await _presupuestoController.GetByClienteIdAsync(_currentEditClienteId);
                var pagos = await _pagoController.GetByClienteIdAsync(_currentEditClienteId);
                var notas = await _anotacionController.GetByClienteIdAsync(_currentEditClienteId);

                string nombre = cliente.Data?.Nombre ?? "(sin nombre)";
                string contacto = cliente.Data?.Contacto ?? "";

                PresupuestoPdfGenerator.GenerarPdfHistoriaPaciente(
                    sfd.FileName,
                    nombre,
                    contacto,
                    presus.Data ?? new List<PresupuestoDetalleDto>(),
                    notas.Data ?? new List<AnotacionDto>(),
                    pagos.Data ?? new List<PagoDto>(),
                    cliente.Data?.Dni);

                // ID-015: validar que el PDF se generó correctamente antes de abrirlo.
                if (EsArchivoValidoParaAbrir(sfd.FileName))
                {
                    var psi = new System.Diagnostics.ProcessStartInfo(sfd.FileName) { UseShellExecute = true };
                    System.Diagnostics.Process.Start(psi);
                }
                else
                {
                    MessageBox.Show("El archivo de historia se generó pero no se pudo abrir. Verifique el visor de PDF.", "Historia del paciente", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo generar la historia del paciente: {ex.Message}", "Historia del paciente", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        private void BackupEstado_Click(object sender, MouseButtonEventArgs e) => AbrirMenuDebajo(bdrBackupEstado);

        private void BtnHerramientas_Click(object sender, RoutedEventArgs e) => AbrirMenuDebajo(btnHerramientas);

        /// <summary>Herramientas → Estado de cuentas. Si se elige un presupuesto, se abre en el editor.</summary>
        private async void MenuEstadoCuentas_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var ventana = new EstadoCuentasWindow(_presupuestoController) { Owner = this };
                if (ventana.ShowDialog() == true && ventana.PresupuestoParaAbrir is int id)
                    await _editorCoordinator.CargarPresupuestoAsync(id);
            }
            catch (Exception ex)
            {
                GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, "EstadoCuentas");
                MostrarError($"No se pudo abrir el estado de cuentas: {ex.Message}", "Estado de cuentas");
            }
        }

        private static void AbrirMenuDebajo(FrameworkElement? elemento)
        {
            if (elemento?.ContextMenu == null) return;
            elemento.ContextMenu.PlacementTarget = elemento;
            elemento.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            elemento.ContextMenu.IsOpen = true;
        }

        private async void MenuBackupAhora_Click(object sender, RoutedEventArgs e)
        {
            var confirm = MessageBox.Show(
                "¿Realmente desea generar un backup de la base de datos?\n\n" +
                $"Se guardará un respaldo completo en:\n{AppPaths.BackupsDir}\n\n" +
                "junto con un instructivo que indica la fecha y el rango de datos resguardados.",
                "Confirmar backup de la base de datos",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes)
                return;

            var result = await _backupService.BackupNowAsync();
            ActualizarIndicadorBackup();
            if (result.Success)
                MessageBox.Show(result.Message, "Backup de la base de datos", MessageBoxButton.OK, MessageBoxImage.Information);
            else
                MessageBox.Show(result.Message ?? "No se pudo generar el backup.", "Backup de la base de datos", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private async void MenuExportarBackup_Click(object sender, RoutedEventArgs e)
        {
            var sfd = new SaveFileDialog
            {
                FileName = $"DentiPlan_Backup_{DateTime.Now:yyyyMMdd_HHmm}.db",
                Filter = "Base de datos SQLite (*.db)|*.db",
                Title = "Exportar backup de DentiPlan (USB / Drive / Carpeta)"
            };
            if (sfd.ShowDialog() != true) return;

            var result = await _backupService.ExportarBackupAAsync(sfd.FileName);
            if (result.Success)
                MessageBox.Show(result.Message, "Exportar Backup", MessageBoxButton.OK, MessageBoxImage.Information);
            else
                MessageBox.Show(result.Message ?? "No se pudo exportar el backup.", "Exportar Backup", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private async void MenuRestaurarBackup_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                InitialDirectory = Directory.Exists(AppPaths.BackupsDir) ? AppPaths.BackupsDir : AppPaths.DatabaseDir,
                Filter = "Base de datos SQLite (*.db)|*.db|Todos los archivos (*.*)|*.*",
                Title = "Seleccionar archivo de backup (.db) para restaurar"
            };
            if (ofd.ShowDialog() != true) return;

            var confirm = MessageBox.Show(
                $"¿Está seguro de que desea restaurar la base de datos desde:\n{ofd.FileName}?\n\n" +
                "• Primero se verificará la integridad del archivo seleccionado.\n" +
                "• Se guardará automáticamente un backup preventivo de sus datos actuales antes de reemplazarlos.",
                "Confirmar Restauración de Base de Datos",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            var result = await _backupService.RestaurarBackupDesdeAsync(ofd.FileName);
            if (result.Success)
            {
                LimpiarEditor();
                MostrarTab(0);
                await Helpers.SafeAsync.RunAsync(() => _presupuestoCoordinator.RefrescarTodoAsync());
                MessageBox.Show(result.Message, "Restauración completada", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(result.Message ?? "No se pudo restaurar el backup.", "Error al restaurar", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MenuAbrirCarpetaBackups_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.BackupsDir);
                var psi = new System.Diagnostics.ProcessStartInfo(AppPaths.BackupsDir) { UseShellExecute = true };
                System.Diagnostics.Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo abrir la carpeta de backups: {ex.Message}", "Backup", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            // Backup automático al cerrar: lo hacemos ANTES de cerrar para no perder datos.
            // Cancelamos el cierre, esperamos el backup (fuera del hilo UI) y recién cerramos.
            if (_cerrandoPorBackup) return;
            _cerrandoPorBackup = true;
            e.Cancel = true;
            _timerBackup?.Stop();

            _ = Task.Run(async () =>
            {
                try
                {
                    await _backupService.BackupNowAsync();
                }
                catch (Exception ex)
                {
                    // El cierre no debe fallar por un error de backup, pero sí dejamos traza.
                    try { GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, "BackupCierre"); } catch { }
                }
                finally
                {
                    // Volver al hilo UI para cerrar la ventana de forma segura.
                    Dispatcher.Invoke(() => Close());
                }
            });
        }

        private async void BtnGuardarUnificado_Click(object sender, RoutedEventArgs e) => await Helpers.SafeAsync.RunAsync(() => _presupuestoCoordinator.GuardarUnificadoAsync());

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

        private void TxtEditDni_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (lblEditDniWarning == null || txtEditDni == null) return;
            lblEditDniWarning.Visibility = (txtEditDni.Text?.Trim() != (_originalEditDni ?? string.Empty)) ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void BtnGuardarEdicion_Click(object sender, RoutedEventArgs e) => await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.GuardarEdicionAsync());
        private void BtnCancelarEdicion_Click(object sender, RoutedEventArgs e) => _editorCoordinator.CancelarEdicion();
        private async void BtnEliminarCliente_Click(object sender, RoutedEventArgs e) => await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.EliminarClienteAsync());
        private async void BtnEditRegistrarPago_Click(object sender, RoutedEventArgs e) => await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.RegistrarPagoAsync());
        private async void BtnAnularPago_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int idPago && idPago > 0)
                await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.AnularPagoAsync(idPago));
        }

        private async void BtnReciboPago_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is PagoDto pago)
                await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.ExportarReciboPagoPdfAsync(pago));
        }
        private async void BtnEditAgregarAnotacion_Click(object sender, RoutedEventArgs e) => await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.AgregarAnotacionAsync());

        private async void BtnVerAnotacionesDetalle_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEditClienteId <= 0)
            {
                MessageBox.Show("Seleccione un presupuesto y su cliente para ver el historial de anotaciones.",
                    "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string nombre = lblEditCliente?.Text?.Replace("Cliente: ", "")?.Trim() ?? string.Empty;
            var ventana = new AnotacionesDetalleWindow(_currentEditClienteId, nombre, _anotacionController)
            {
                Owner = this
            };
            ventana.ShowDialog();

            // Las notas agregadas en la ventana de detalle tienen que verse en el panel.
            await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.RecargarAnotacionesAsync(), "Anotaciones");
        }

        private async void BtnExportarPdf_Click(object sender, RoutedEventArgs e) => await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.ExportarPdfAsync());

        private void BtnEditarAranceles_Click(object sender, RoutedEventArgs e)
        {
            var editor = new EditorArancelesWindow { Owner = this };
            editor.ShowDialog();
        }

        private void BtnConfigConsultorio_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new ConfiguracionConsultorioWindow { Owner = this };
            ventana.ShowDialog();
        }

        private void BtnRecalcularAranceles_Click(object sender, RoutedEventArgs e)
        {
            string trat = txtEditTratamiento?.Text?.Trim() ?? string.Empty;
            string desc = txtEditDescripcion?.Text ?? string.Empty;

            var (recalculado, nuevoMonto, nuevaDesc) = UiHelpers.RecalcularPresupuestoConArancelesVigentes(trat, desc);
            if (!recalculado || nuevoMonto <= 0m)
            {
                MessageBox.Show(
                    "No se encontraron prestaciones del nomenclador para recalcular automáticamente.\n" +
                    "Puede editar el Monto Total manualmente.",
                    "Recalcular con aranceles actuales", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (txtEditMonto != null) txtEditMonto.Text = Helpers.DecimalExtensions.FormatMonto(nuevoMonto);
            if (txtEditDescripcion != null) txtEditDescripcion.Text = nuevaDesc;

            // Recalcular sugerencia de cuotas 40% / 20% / 20% / 20%
            decimal sena = Math.Round(nuevoMonto * 0.40m, 2);
            decimal cuota = Math.Round(nuevoMonto * 0.20m, 2);
            decimal cuota3 = nuevoMonto - (sena + cuota + cuota);
            if (txtEditPagoSenaMonto != null) txtEditPagoSenaMonto.Text = Helpers.DecimalExtensions.FormatMonto(sena);
            if (txtEditPagoC1Monto != null) txtEditPagoC1Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota);
            if (txtEditPagoC2Monto != null) txtEditPagoC2Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota);
            if (txtEditPagoC3Monto != null) txtEditPagoC3Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota3);

            MessageBox.Show(
                $"Monto recalculado a {nuevoMonto:C2} según los aranceles vigentes.\n\nPulse 'Guardar Cambios' para confirmar.",
                "Aranceles actualizados", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void DecimalTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
            => UiHelpers.HandleDecimalPreviewTextInput(sender, e);

        // Formato de montos en cultura argentina: "500.000,00" (punto = miles, coma = decimales).
        // La lógica vive en DecimalExtensions (testeable); aquí solo se usa.

        /// <summary>
        /// Al perder el foco, reformatea el TextBox de monto como "500.000,00".
        /// </summary>
        private void MontoTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is not TextBox tb) return;
            decimal v = Helpers.DecimalExtensions.ParseMonto(tb.Text);
            tb.Text = Helpers.DecimalExtensions.FormatMonto(v);
        }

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
            if (dgvPresupuestos != null) dgvPresupuestos.ItemsSource = _listadoGeneral.ToList();
        }

        public void MostrarResumenDashboard(ResumenDashboardDto resumen)
        {
            if (resumen == null) return;

            // Cobrado este mes + comparación + barrita
            if (lblKpiCobradoMes != null)
                lblKpiCobradoMes.Text = resumen.CobradoMesActual.ToString("C2");
            if (lblKpiCobradoVariacion != null)
            {
                var variacion = PanelDelDia.VariacionPorcentual(resumen.CobradoMesActual, resumen.CobradoMesAnterior);
                lblKpiCobradoVariacion.Text = variacion == null && resumen.UltimosMeses.Count > 0
                    ? $"Sin cobros en {resumen.NombreMesAnterior} para comparar"
                    : PanelDelDia.TextoVariacion(variacion, resumen.NombreMesAnterior);
                lblKpiCobradoVariacion.Foreground = variacion switch
                {
                    > 0 => new SolidColorBrush(Color.FromRgb(5, 150, 105)),
                    < 0 => new SolidColorBrush(Color.FromRgb(185, 28, 28)),
                    _ => new SolidColorBrush(Color.FromRgb(71, 85, 105))
                };
            }
            DibujarBarrita(resumen.UltimosMeses);

            // Saldo pendiente
            if (lblKpiSaldoPendiente != null)
                lblKpiSaldoPendiente.Text = resumen.SaldoPendienteTotal.ToString("C2");
            if (lblKpiSaldoDetalle != null)
                lblKpiSaldoDetalle.Text = resumen.PresupuestosConSaldo == 1
                    ? "1 presupuesto con saldo" : $"{resumen.PresupuestosConSaldo} presupuestos con saldo";

            // Para cobrar
            if (lblKpiAtrasado != null)
                lblKpiAtrasado.Text = resumen.MontoAtrasado.ToString("C2");
            if (lblKpiAtrasadoDetalle != null)
                lblKpiAtrasadoDetalle.Text = resumen.PacientesAtrasados == 0
                    ? "Nadie atrasado ✓"
                    : (resumen.PacientesAtrasados == 1 ? "1 paciente atrasado" : $"{resumen.PacientesAtrasados} pacientes atrasados")
                      + (resumen.CuotasVencidas > 0 ? $" · {resumen.CuotasVencidas} cuota(s) vencida(s)" : "");
            if (lblKpiSemana != null)
                lblKpiSemana.Text = resumen.CuotasSemana == 0
                    ? "Esta semana no vence ninguna cuota"
                    : $"Esta semana vencen {resumen.CuotasSemana} cuota(s): {resumen.MontoSemana:C2} ›";

            // Presupuestos
            if (lblKpiPresupuestos != null)
                lblKpiPresupuestos.Text = $"{resumen.PresupuestosActivos} activos · {resumen.PresupuestosSaldados} saldados";
            if (lblKpiVencidos != null)
                lblKpiVencidos.Text = resumen.PresupuestosVencidos == 0
                    ? "Ninguno vencido sin aceptar"
                    : $"⚠ {resumen.PresupuestosVencidos} vencido(s) sin aceptar";

            MostrarProximosVencimientos(resumen);
        }

        /// <summary>Panel "Próximos vencimientos" debajo del listado.</summary>
        private void MostrarProximosVencimientos(ResumenDashboardDto resumen)
        {
            var items = resumen.ProximosVencimientos ?? new List<VencimientoProximoDto>();
            if (lstProximosVencimientos != null) lstProximosVencimientos.ItemsSource = items;
            if (lblSinVencimientos != null)
                lblSinVencimientos.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (lblProximosVencimientosInfo != null)
            {
                int resto = resumen.TotalProximosVencimientos - items.Count;
                lblProximosVencimientosInfo.Text = items.Count == 0
                    ? string.Empty
                    : $"Vencidas y próximos {PanelDelDia.DiasProximosVencimientos} días" + (resto > 0 ? $" · y {resto} más" : string.Empty);
            }
        }

        /// <summary>Barras de los últimos 6 meses (la del mes actual más oscura) con el monto en el tooltip.</summary>
        private void DibujarBarrita(List<IngresoMensualDto> meses)
        {
            if (pnlSparkline == null) return;
            pnlSparkline.Children.Clear();
            if (meses == null || meses.Count == 0) return;

            decimal max = meses.Max(m => m.Total);
            var cultura = new System.Globalization.CultureInfo("es-AR");
            for (int i = 0; i < meses.Count; i++)
            {
                var m = meses[i];
                double alto = max <= 0 ? 2 : Math.Max(2, (double)(m.Total / max) * 30);
                bool actual = i == meses.Count - 1;
                pnlSparkline.Children.Add(new System.Windows.Shapes.Rectangle
                {
                    Width = 7,
                    Height = alto,
                    Margin = new Thickness(1, 0, 1, 0),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    RadiusX = 1.5,
                    RadiusY = 1.5,
                    Fill = new SolidColorBrush(actual ? Color.FromRgb(5, 150, 105) : Color.FromRgb(167, 243, 208)),
                    ToolTip = $"{cultura.DateTimeFormat.GetMonthName(m.Mes)} {m.Anio}: {m.Total.ToString("C2", cultura)}"
                });
            }
        }

        public void MostrarFiltroRapido(FiltroRapido filtro)
        {
            if (lblFiltroRapido != null) lblFiltroRapido.Text = "Filtro: " + PanelDelDia.NombreFiltro(filtro);
            if (bdrFiltroRapido != null)
                bdrFiltroRapido.Visibility = filtro == FiltroRapido.Ninguno ? Visibility.Collapsed : Visibility.Visible;

            // La tarjeta del filtro activo queda resaltada.
            void Marcar(Button? card, bool activa)
            {
                if (card == null) return;
                card.Background = activa
                    ? new SolidColorBrush(Color.FromRgb(240, 253, 250))
                    : Brushes.White;
                card.BorderThickness = activa ? new Thickness(2, 2, 2, 4) : new Thickness(1, 1, 1, 3);
            }
            Marcar(cardSaldo, filtro == FiltroRapido.ConSaldo);
            Marcar(cardParaCobrar, filtro == FiltroRapido.Atrasados || filtro == FiltroRapido.VencenEstaSemana);
            Marcar(cardPresupuestos, filtro == FiltroRapido.PresupuestosVencidos);
        }

        private void CardCobrado_Click(object sender, RoutedEventArgs e) => BtnReportesIngresos_Click(sender, e);
        private void CardSaldo_Click(object sender, RoutedEventArgs e) => _presupuestoCoordinator.AlternarFiltroRapido(FiltroRapido.ConSaldo);
        private void CardParaCobrar_Click(object sender, RoutedEventArgs e) => _presupuestoCoordinator.AlternarFiltroRapido(FiltroRapido.Atrasados);
        private void CardPresupuestos_Click(object sender, RoutedEventArgs e) => _presupuestoCoordinator.AlternarFiltroRapido(FiltroRapido.PresupuestosVencidos);
        private void BtnQuitarFiltroRapido_Click(object sender, RoutedEventArgs e) => _presupuestoCoordinator.QuitarFiltroRapido();

        /// <summary>
        /// La tarjeta roja es un botón (su clic filtra los atrasados), pero adentro tiene dos textos
        /// con su propia acción: "Por mes" y "Esta semana vencen…". Se resuelve acá, antes de que
        /// el botón tome el clic: si el mouse está sobre uno de esos textos, se hace su acción y el
        /// clic no llega al botón.
        /// </summary>
        private void CardParaCobrar_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (bdrDeudoresPorMes != null && bdrDeudoresPorMes.IsVisible && bdrDeudoresPorMes.IsMouseOver)
            {
                e.Handled = true;
                AlternarDeudoresPorMes();
            }
            else if (lblKpiSemana != null && lblKpiSemana.IsMouseOver && !string.IsNullOrEmpty(lblKpiSemana.Text))
            {
                e.Handled = true;
                _presupuestoCoordinator.AlternarFiltroRapido(FiltroRapido.VencenEstaSemana);
            }
        }

        public void AplicarFiltro()
        {
            if (txtPagoBuscar == null || txtPagoBuscarDni == null) return;

            string search = txtPagoBuscar.Text?.Trim() ?? string.Empty;
            string searchDni = txtPagoBuscarDni.Text?.Trim() ?? string.Empty;

            _presupuestoCoordinator.AplicarFiltro(search, searchDni);
        }

        public void MostrarAlertas(IEnumerable<GrupoDeudorMes> gruposDeudores, bool alertasDescartadas)
        {
            if (lstAlertas == null) return;
            var grupos = gruposDeudores?.ToList() ?? new List<GrupoDeudorMes>();
            int deudasActivas = grupos.Sum(g => g.Deudores.Count);
            lstAlertas.ItemsSource = grupos;

            // Aplicar expansion inicial: el mes actual abierto, los demas colapsados.
            // El binding de IsExpanded no se aplica de forma fiable en expanders generados
            // por ItemsControl, asi que lo forzamos por codigo tras generar los contenedores.
            if (deudasActivas > 0)
            {
                lstAlertas.Dispatcher.BeginInvoke(new Action(() =>
                {
                    foreach (var item in lstAlertas.Items)
                    {
                        var container = lstAlertas.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
                        if (container == null) continue;
                        var expander = FindVisualChild<Expander>(container, "expMes");
                        if (expander != null && item is GrupoDeudorMes g)
                            expander.IsExpanded = g.EsMesActual;
                    }
                }), System.Windows.Threading.DispatcherPriority.Loaded);
            }

            if (deudasActivas > 0)
            {
                var hoy = DateTime.Today;
                var deudores = grupos.SelectMany(g => g.Deudores).ToList();
                decimal atrasado = deudores.Sum(d => PanelDelDia.MontoAtrasado(d, hoy));
                int pacientes = deudores.Select(d => d.IdCliente).Distinct().Count();

                if (lblAlertaInfo != null) lblAlertaInfo.Text = "* Pacientes con cuotas vencidas sin pagar, agrupados por mes de aviso.";
                if (grpAlertas != null)
                {
                    grpAlertas.Header = "⚠️ Pagos atrasados por mes · "
                        + (pacientes == 1 ? "1 paciente" : $"{pacientes} pacientes") + $" · {atrasado:C2}";
                    grpAlertas.Visibility = alertasDescartadas ? Visibility.Collapsed : Visibility.Visible;
                }
                if (lnkDeudoresPorMes != null)
                {
                    lnkDeudoresPorMes.Text = alertasDescartadas ? "Por mes ▾" : "Ocultar ▴";
                    if (bdrDeudoresPorMes != null) bdrDeudoresPorMes.Visibility = Visibility.Visible;
                }
            }
            else
            {
                if (grpAlertas != null) grpAlertas.Visibility = Visibility.Collapsed;
                if (bdrDeudoresPorMes != null) bdrDeudoresPorMes.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>"Por mes" de la tarjeta roja: abre o cierra el detalle de deudores por mes.</summary>
        private void AlternarDeudoresPorMes()
        {
            if (grpAlertas != null && grpAlertas.Visibility == Visibility.Visible)
                _presupuestoCoordinator.AceptarAlertasSolicitado();
            else
                _presupuestoCoordinator.VerAlertasSolicitado();
        }

        // ------------------------------------------------------------------
        //  Atajos de teclado
        // ------------------------------------------------------------------

        /// <summary>Qué hace cada atajo (público y puro para poder testearlo).</summary>
        public enum AccionAtajo { Ninguna, Nuevo, Buscar, Guardar, ExportarPdf, Escape }

        public static AccionAtajo AtajoPara(Key tecla, ModifierKeys modificadores)
        {
            if (modificadores == ModifierKeys.Control)
            {
                return tecla switch
                {
                    Key.N => AccionAtajo.Nuevo,
                    Key.F => AccionAtajo.Buscar,
                    Key.S => AccionAtajo.Guardar,
                    Key.P => AccionAtajo.ExportarPdf,
                    _ => AccionAtajo.Ninguna
                };
            }
            return modificadores == ModifierKeys.None && tecla == Key.Escape ? AccionAtajo.Escape : AccionAtajo.Ninguna;
        }

        private bool EnModoEdicion => tabForms != null && tabForms.SelectedIndex == 1;

        /// <summary>
        /// KeyDown (no PreviewKeyDown): si un control ya usó la tecla (por ejemplo Esc para cerrar
        /// un desplegable), llega marcada como manejada y no se hace nada.
        /// </summary>
        private async void MainWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Handled) return;
            var accion = AtajoPara(e.Key, Keyboard.Modifiers);
            if (accion == AccionAtajo.Ninguna) return;
            e.Handled = true;

            switch (accion)
            {
                case AccionAtajo.Nuevo:
                    _editorCoordinator.CancelarEdicion();
                    txtCliDni?.Focus();
                    break;

                case AccionAtajo.Buscar:
                    txtPagoBuscar?.Focus();
                    txtPagoBuscar?.SelectAll();
                    break;

                case AccionAtajo.Guardar:
                    if (EnModoEdicion)
                        await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.GuardarEdicionAsync());
                    else
                        await Helpers.SafeAsync.RunAsync(() => _presupuestoCoordinator.GuardarUnificadoAsync());
                    break;

                case AccionAtajo.ExportarPdf:
                    if (EnModoEdicion)
                        await Helpers.SafeAsync.RunAsync(() => _editorCoordinator.ExportarPdfAsync());
                    break;

                case AccionAtajo.Escape:
                    // Primero borra la búsqueda si se está escribiendo en ella; si no, sale de la edición.
                    if ((txtPagoBuscar?.IsKeyboardFocusWithin == true && !string.IsNullOrEmpty(txtPagoBuscar.Text)) ||
                        (txtPagoBuscarDni?.IsKeyboardFocusWithin == true && !string.IsNullOrEmpty(txtPagoBuscarDni.Text)))
                    {
                        txtPagoBuscar!.Clear();
                        txtPagoBuscarDni?.Clear();
                    }
                    else if (EnModoEdicion)
                    {
                        _editorCoordinator.CancelarEdicion();
                    }
                    else
                    {
                        e.Handled = false;
                    }
                    break;
            }
        }

        private void BtnVerAlertas_Click(object sender, RoutedEventArgs e) => _presupuestoCoordinator.VerAlertasSolicitado();
        private void BtnAceptarAlerta_Click(object sender, RoutedEventArgs e) => _presupuestoCoordinator.AceptarAlertasSolicitado();

        private void BtnAlertaCobrar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int id)
                _ = _editorCoordinator.CargarPresupuestoAsync(id);
        }

        /// <summary>
        /// Busca de forma recursiva un hijo visual del tipo T con el x:Name indicado.
        /// Se usa para aplicar IsExpanded a los Expanders generados por el ItemsControl de deudores.
        /// </summary>
        private static T? FindVisualChild<T>(DependencyObject parent, string? name = null) where T : DependencyObject
        {
            if (parent == null) return null;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T t && (name == null || (child as FrameworkElement)?.Name == name))
                    return t;
                var found = FindVisualChild<T>(child, name);
                if (found != null) return found;
            }
            return null;
        }

        public void LimpiarAlta()
        {
            _altaAutocompletadaPorDni = false;
            txtCliNombre?.Clear();
            txtCliContacto?.Clear();
            txtCliDni?.Clear();
            if (lblCliExistenteInfo != null)
            {
                lblCliExistenteInfo.Text = string.Empty;
                lblCliExistenteInfo.Visibility = Visibility.Collapsed;
            }
            txtPresTratamiento?.Clear();
            txtPresDoctor?.Clear();
            if (cmbPresEstado != null && cmbPresEstado.Items.Count > 0) cmbPresEstado.SelectedIndex = 0;
            if (txtPresValidezDias != null) txtPresValidezDias.Text = "15";
            txtPresDescripcion?.Clear();
            if (txtPresMonto != null) txtPresMonto.Text = "0,00";
            if (cmbPresMes != null && cmbPresMes.Items.Count > 0) cmbPresMes.SelectedIndex = DateTime.Now.Month - 1;
            InicializarFechasAlta();
        }

        /// <summary>
        /// True cuando Nombre y Contacto del alta los completó el autocompletado por DNI. Si
        /// después el DNI cambia a uno que no existe, esos datos son del paciente anterior y
        /// se borran (antes quedaban "pegados" y se guardaban con el DNI nuevo).
        /// </summary>
        private bool _altaAutocompletadaPorDni;

        private async void TxtCliDni_LostFocus(object sender, RoutedEventArgs e)
        {
            string dni = Helpers.DniHelper.Normalizar(txtCliDni?.Text);
            if (txtCliDni != null && txtCliDni.Text != dni) txtCliDni.Text = dni;
            await Helpers.SafeAsync.RunAsync(() => _presupuestoCoordinator.BuscarClienteExistentePorDniAsync(dni));
        }

        public void AutocompletarClienteExistente(ClienteDto? cliente)
        {
            if (cliente != null)
            {
                if (txtCliNombre != null) txtCliNombre.Text = cliente.Nombre;
                if (txtCliContacto != null) txtCliContacto.Text = cliente.Contacto;
                _altaAutocompletadaPorDni = true;
                if (lblCliExistenteInfo != null)
                {
                    lblCliExistenteInfo.Text = $"✓ Paciente existente detectado: {cliente.Nombre} (se vinculará a su historial).";
                    lblCliExistenteInfo.Visibility = Visibility.Visible;
                }
            }
            else
            {
                if (_altaAutocompletadaPorDni)
                {
                    txtCliNombre?.Clear();
                    txtCliContacto?.Clear();
                    _altaAutocompletadaPorDni = false;
                }
                if (lblCliExistenteInfo != null)
                {
                    lblCliExistenteInfo.Text = string.Empty;
                    lblCliExistenteInfo.Visibility = Visibility.Collapsed;
                }
            }
        }

        public void InicializarFechasAlta()
        {
            var fechas = UiHelpers.CalcularVencimientosPlan(DateTime.Today);
            if (dpPagoSenaFecha != null) dpPagoSenaFecha.SelectedDate = fechas[0];
            if (dpPagoC1Fecha != null) dpPagoC1Fecha.SelectedDate = fechas[1];
            if (dpPagoC2Fecha != null) dpPagoC2Fecha.SelectedDate = fechas[2];
            if (dpPagoC3Fecha != null) dpPagoC3Fecha.SelectedDate = fechas[3];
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
                (Helpers.DecimalExtensions.ParseMonto(actual) == 0m);
            if (vacioOCero)
                campoMonto.Text = tratamiento.ArancelVigente.ToString("0.##", inv);
        }

        private void BtnSumarPrestacionAlta_Click(object sender, RoutedEventArgs e)
            => SumarPrestacionACampos(txtPresTratamiento, txtPresMonto, txtPresDescripcion);

        private void BtnSumarPrestacionEdit_Click(object sender, RoutedEventArgs e)
            => SumarPrestacionACampos(txtEditTratamiento, txtEditMonto, txtEditDescripcion);

        private static void SumarPrestacionACampos(
            Controls.AutoCompleteTratamientoBox? campoTratamiento,
            TextBox? campoMonto,
            TextBox? campoDescripcion)
        {
            if (campoTratamiento == null || campoMonto == null || campoDescripcion == null) return;

            string textoActual = campoTratamiento.Text?.Trim() ?? string.Empty;
            var prestacion = campoTratamiento.TratamientoSeleccionado ?? CatalogoTratamientos.Interpretar(textoActual);
            if (prestacion == null && string.IsNullOrEmpty(textoActual))
            {
                MessageBox.Show("Escriba o seleccione una prestación antes de pulsar '+ Sumar'.",
                    "Sumar prestación", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            decimal montoActual = Helpers.DecimalExtensions.ParseMonto(campoMonto.Text);
            string descActual = campoDescripcion.Text ?? string.Empty;

            // Si el monto actual coincide exactamente con el arancel de la primera prestación recién sugerida
            // y la descripción aún no incluye su línea detallada, evitamos duplicar el monto de la primera.
            if (prestacion != null &&
                montoActual == prestacion.ArancelVigente &&
                !descActual.Contains(prestacion.Codigo, StringComparison.OrdinalIgnoreCase))
            {
                montoActual = 0m;
            }

            var (nuevoMonto, nuevaDesc, _) = UiHelpers.AcumularPrestacionEnPresupuesto(
                montoActual, descActual, textoActual, prestacion, textoActual);

            campoMonto.Text = Helpers.DecimalExtensions.FormatMonto(nuevoMonto);
            campoDescripcion.Text = nuevaDesc;
        }

        public CreatePresupuestoUnificadoDto LeerDatosAlta()
        {
            string nombre = txtCliNombre?.Text?.Trim() ?? "";
            string contacto = txtCliContacto?.Text?.Trim() ?? "";
            string dni = Helpers.DniHelper.Normalizar(txtCliDni?.Text);
            string descripcion = txtPresDescripcion?.Text?.Trim() ?? "";
            decimal montoTotal = Helpers.DecimalExtensions.ParseMonto(txtPresMonto?.Text);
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
                decimal cMonto = Helpers.DecimalExtensions.ParseMonto(item.montoStr);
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
                if (txtEditNombre != null) txtEditNombre.Text = cliente?.Nombre ?? "";
                if (txtEditContacto != null) txtEditContacto.Text = cliente?.Contacto ?? "";
                if (txtEditDni != null) txtEditDni.Text = cliente?.Dni ?? "";
                _originalEditNombre = cliente?.Nombre ?? "";
                _originalEditContacto = cliente?.Contacto ?? "";
                _originalEditDni = cliente?.Dni ?? "";
                if (lblEditDniWarning != null) lblEditDniWarning.Visibility = Visibility.Collapsed;

                if (txtEditTratamiento != null) txtEditTratamiento.Text = p.Tratamiento ?? "";
                if (txtEditDoctor != null) txtEditDoctor.Text = p.Doctor ?? "";
                if (txtEditValidezDias != null) txtEditValidezDias.Text = p.ValidezDias.ToString();

                if (brdEditVencido != null && lblEditVencido != null)
                {
                    if (p.EstaVencido)
                    {
                        var fechaVenc = p.FechaCreacion.Date.AddDays(p.ValidezDias);
                        lblEditVencido.Text = $"⚠ Presupuesto vencido el {fechaVenc:dd/MM/yyyy} ({p.ValidezDias} días desde {p.FechaCreacion:dd/MM/yyyy}).";
                        brdEditVencido.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        brdEditVencido.Visibility = Visibility.Collapsed;
                    }
                }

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

                if (txtEditMonto != null) txtEditMonto.Text = Helpers.DecimalExtensions.FormatMonto(p.MontoTotal);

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
                            if (txtEditPagoSenaMonto != null) txtEditPagoSenaMonto.Text = Helpers.DecimalExtensions.FormatMonto(cuota.Monto);
                            UiHelpers.SetComboBoxSelectedText(cmbEditPagoSenaModalidad, cuota.Modalidad);
                        }
                        else if (idx == 1)
                        {
                            if (txtEditPagoC1Concepto != null) txtEditPagoC1Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC1Fecha != null) dpEditPagoC1Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC1Monto != null) txtEditPagoC1Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota.Monto);
                            UiHelpers.SetComboBoxSelectedText(cmbEditPagoC1Modalidad, cuota.Modalidad);
                        }
                        else if (idx == 2)
                        {
                            if (txtEditPagoC2Concepto != null) txtEditPagoC2Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC2Fecha != null) dpEditPagoC2Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC2Monto != null) txtEditPagoC2Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota.Monto);
                            UiHelpers.SetComboBoxSelectedText(cmbEditPagoC2Modalidad, cuota.Modalidad);
                        }
                        else if (idx == 3)
                        {
                            if (txtEditPagoC3Concepto != null) txtEditPagoC3Concepto.Text = cuota.Concepto ?? "";
                            if (dpEditPagoC3Fecha != null) dpEditPagoC3Fecha.SelectedDate = cuota.FechaLimite;
                            if (txtEditPagoC3Monto != null) txtEditPagoC3Monto.Text = Helpers.DecimalExtensions.FormatMonto(cuota.Monto);
                            UiHelpers.SetComboBoxSelectedText(cmbEditPagoC3Modalidad, cuota.Modalidad);
                        }
                        idx++;
                    }
                }

                // saldoRestante negativo = el paciente pagó de más (saldo a favor, ID-012).
                if (lblEditSaldoPendiente != null)
                    lblEditSaldoPendiente.Text = saldoRestante >= 0
                        ? $"Saldo Pendiente: $ {Helpers.DecimalExtensions.FormatMonto(saldoRestante)}"
                        : $"Saldo a favor del paciente: $ {Helpers.DecimalExtensions.FormatMonto(-saldoRestante)}";
                if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0,00";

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
            if (txtEditPagoSenaMonto != null) txtEditPagoSenaMonto.Text = "0,00";
            if (cmbEditPagoSenaModalidad != null && cmbEditPagoSenaModalidad.Items.Count > 0) cmbEditPagoSenaModalidad.SelectedIndex = 0;

            if (txtEditPagoC1Concepto != null) txtEditPagoC1Concepto.Text = "Cuota 1 (Mes 1)";
            if (dpEditPagoC1Fecha != null) dpEditPagoC1Fecha.SelectedDate = null;
            if (txtEditPagoC1Monto != null) txtEditPagoC1Monto.Text = "0,00";
            if (cmbEditPagoC1Modalidad != null && cmbEditPagoC1Modalidad.Items.Count > 0) cmbEditPagoC1Modalidad.SelectedIndex = 0;

            if (txtEditPagoC2Concepto != null) txtEditPagoC2Concepto.Text = "Cuota 2 (Mes 2)";
            if (dpEditPagoC2Fecha != null) dpEditPagoC2Fecha.SelectedDate = null;
            if (txtEditPagoC2Monto != null) txtEditPagoC2Monto.Text = "0,00";
            if (cmbEditPagoC2Modalidad != null && cmbEditPagoC2Modalidad.Items.Count > 0) cmbEditPagoC2Modalidad.SelectedIndex = 0;

            if (txtEditPagoC3Concepto != null) txtEditPagoC3Concepto.Text = "Cuota 3 (Mes 3)";
            if (dpEditPagoC3Fecha != null) dpEditPagoC3Fecha.SelectedDate = null;
            if (txtEditPagoC3Monto != null) txtEditPagoC3Monto.Text = "0,00";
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
                        lstEditAnotaciones.Items.Add(AnotacionesHelper.LineaListado(note));
                }
            }

            if (txtEditNuevaAnotacion != null) txtEditNuevaAnotacion.Clear();
        }

        public void RecargarPagos(IEnumerable<PagoDto> pagos)
        {
            if (dgvEditPagos == null) return;
            dgvEditPagos.ItemsSource = pagos?.ToList() ?? new List<PagoDto>();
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
            _originalEditNombre = string.Empty;
            _originalEditContacto = string.Empty;
            _originalEditDni = string.Empty;

            if (lblEditId != null) lblEditId.Text = "ID Presupuesto: -";
            if (lblEditCliente != null) lblEditCliente.Text = "Cliente: -";
            if (txtEditNombre != null) txtEditNombre.Clear();
            if (txtEditContacto != null) txtEditContacto.Clear();
            if (txtEditDni != null) txtEditDni.Clear();
            if (lblEditDniWarning != null) lblEditDniWarning.Visibility = Visibility.Collapsed;

            if (txtEditTratamiento != null) txtEditTratamiento.Clear();
            if (txtEditDoctor != null) txtEditDoctor.Clear();
            if (cmbEditEstado != null && cmbEditEstado.Items.Count > 0) cmbEditEstado.SelectedIndex = 0;
            if (txtEditValidezDias != null) txtEditValidezDias.Text = "15";
            if (brdEditVencido != null) brdEditVencido.Visibility = Visibility.Collapsed;

            if (txtEditMonto != null) txtEditMonto.Text = "0,00";
            if (cmbEditMes != null && cmbEditMes.Items.Count > 0) cmbEditMes.SelectedIndex = DateTime.Now.Month - 1;
            if (txtEditDescripcion != null) txtEditDescripcion.Clear();

            LimpiarCamposCuotas();

            if (lblEditSaldoPendiente != null) lblEditSaldoPendiente.Text = "Saldo Pendiente: $0,00";
            if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0,00";
            if (cmbEditPagoModalidad != null && cmbEditPagoModalidad.Items.Count > 0) cmbEditPagoModalidad.SelectedIndex = 0;
            if (dgvEditPagos != null) dgvEditPagos.ItemsSource = null;
            if (lstEditAnotaciones != null) lstEditAnotaciones.Items.Clear();
            if (txtEditNuevaAnotacion != null) txtEditNuevaAnotacion.Clear();

            if (dgvPresupuestos != null) dgvPresupuestos.SelectedItem = null;
        }

        public void LimpiarMontoPago()
        {
            if (txtEditPagoMonto != null) txtEditPagoMonto.Text = "0,00";
            if (cmbEditPagoModalidad != null && cmbEditPagoModalidad.Items.Count > 0) cmbEditPagoModalidad.SelectedIndex = 0;
        }

        public UpdatePresupuestoDto LeerDatosEdicion()
        {
            if (_currentEditBudgetId <= 0) return null!;

            string nuevoNombre = txtEditNombre?.Text?.Trim() ?? "";
            string nuevoContacto = txtEditContacto?.Text?.Trim() ?? "";
            string nuevoDni = Helpers.DniHelper.Normalizar(txtEditDni?.Text);
            string descripcion = txtEditDescripcion?.Text?.Trim() ?? "";
            decimal monto = Helpers.DecimalExtensions.ParseMonto(txtEditMonto?.Text);
            int mesAviso = (cmbEditMes?.SelectedIndex ?? 0) + 1;
            bool nombreModificado = (nuevoNombre != _originalEditNombre);
            bool contactoModificado = (nuevoContacto != _originalEditContacto);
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
                decimal cMonto = Helpers.DecimalExtensions.ParseMonto(item.montoStr);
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
                NuevoNombre = nombreModificado ? nuevoNombre : null,
                NuevoContacto = contactoModificado ? nuevoContacto : null,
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
                decimal m = Helpers.DecimalExtensions.ParseMonto(txtEditPagoMonto?.Text);
                return m;
            }
        }
        public string EdicionModalidadPago =>
            string.IsNullOrWhiteSpace(cmbEditPagoModalidad?.Text) ? "Efectivo" : cmbEditPagoModalidad.Text.Trim();
        public string EdicionNuevaAnotacion => txtEditNuevaAnotacion?.Text?.Trim() ?? "";

        public EditorPdfInput LeerDatosPdf()
        {
            // ID-017: usar ParseMonto (es-AR) en lugar de Replace(",".") + TryParse(InvariantCulture),
            // que convertía "1.234,56" en "1.234.56" y se perdía el agrupador de miles.
            decimal montoTotal = DecimalExtensions.ParseMonto(txtEditMonto?.Text);
            decimal senaMonto = DecimalExtensions.ParseMonto(txtEditPagoSenaMonto?.Text);
            decimal c1Monto = DecimalExtensions.ParseMonto(txtEditPagoC1Monto?.Text);
            decimal c2Monto = DecimalExtensions.ParseMonto(txtEditPagoC2Monto?.Text);
            decimal c3Monto = DecimalExtensions.ParseMonto(txtEditPagoC3Monto?.Text);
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
            // ID-015: validar existencia y tamaño antes de abrir, para no lanzar Process.Start
            // sobre un archivo inexistente o vacío (p.ej. falló la generación del PDF).
            if (string.IsNullOrEmpty(path) || !EsArchivoValidoParaAbrir(path))
                return;

            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true };
                System.Diagnostics.Process.Start(psi);
            }
            catch { /* el usuario cierra el diálogo o no hay visor; no es crítico */ }
        }

        /// <summary>
        /// ID-015: un archivo es válido para abrir si existe en disco y tiene contenido.
        /// Evita Process.Start sobre rutas nulas, inexistentes o de tamaño cero.
        /// </summary>
        public static bool EsArchivoValidoParaAbrir(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            try { return File.Exists(path) && new FileInfo(path).Length > 0; }
            catch { return false; }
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
            try
            {
                var ventana = new ReportesIngresosWindow(_pagoController) { Owner = this };
                ventana.ShowDialog();
            }
            catch (Exception ex)
            {
                GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, "ReportesIngresos");
                throw;
            }
        }
    }
}
