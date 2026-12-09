using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Helpers;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Entities;
using BudgetManager.Models.Validators;

namespace BudgetManager
{
    /// <summary>
    /// Ventana de detalle de las anotaciones de un cliente: ver el historial, agregar notas con
    /// tipo, editarlas (queda marcada la fecha de edición) y borrarlas (baja lógica).
    /// </summary>
    public partial class AnotacionesDetalleWindow : Window
    {
        private const string OrigenLog = "AnotacionesDetalleWindow";

        private readonly int _clienteId;
        private readonly IAnotacionController _anotacionController;

        /// <summary>Evita guardar dos veces la misma nota (doble clic o Enter repetido).</summary>
        private bool _guardando;

        /// <summary>Nota que se está editando, o null si el formulario está en modo "agregar".</summary>
        private AnotacionDto? _notaEnEdicion;

        public AnotacionesDetalleWindow(int clienteId, string nombreCliente, IAnotacionController anotacionController)
        {
            InitializeComponent();
            _clienteId = clienteId;
            _anotacionController = anotacionController ?? throw new ArgumentNullException(nameof(anotacionController));

            // Mismo límite que el validador: el usuario no puede escribir algo que después se rechace.
            txtNuevaAnotacion.MaxLength = CreateAnotacionDtoValidator.MaxLargoTexto;

            foreach (var tipo in TiposAnotacion.Todos)
                cmbTipoNota.Items.Add(tipo);
            cmbTipoNota.SelectedItem = TiposAnotacion.General;

            lblCliente.Text = string.IsNullOrWhiteSpace(nombreCliente)
                ? $"Cliente #{clienteId}"
                : nombreCliente;
            Title = string.IsNullOrWhiteSpace(nombreCliente)
                ? $"Anotaciones - Cliente #{clienteId}"
                : $"Anotaciones - {nombreCliente}";

            Debug.WriteLine($"[{OrigenLog}] Abierta para cliente {_clienteId} ('{nombreCliente}').");
            Loaded += AnotacionesDetalleWindow_Loaded;
        }

        private async void AnotacionesDetalleWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await Helpers.SafeAsync.RunAsync(CargarAnotacionesAsync, "Anotaciones");
            txtNuevaAnotacion.Focus();
        }

        private async Task CargarAnotacionesAsync()
        {
            if (_clienteId <= 0)
            {
                Debug.WriteLine($"[{OrigenLog}] Carga omitida: cliente inválido ({_clienteId}).");
                dgvAnotaciones.ItemsSource = null;
                return;
            }

            try
            {
                var res = await _anotacionController.GetByClienteIdAsync(_clienteId);
                if (res != null && res.Success && res.Data != null)
                {
                    // El repositorio ya ordena por fecha desc.; solo se materializa para el DataGrid.
                    var lista = res.Data.ToList();
                    dgvAnotaciones.ItemsSource = lista;
                    Debug.WriteLine($"[{OrigenLog}] {lista.Count} anotación(es) cargadas para cliente {_clienteId}.");
                }
                else
                {
                    dgvAnotaciones.ItemsSource = null;
                    Debug.WriteLine($"[{OrigenLog}] Carga fallida para cliente {_clienteId}: {res?.Message ?? "(resultado nulo)"}");
                    if (res != null && !string.IsNullOrEmpty(res.Message))
                        MessageBox.Show(res.Message, "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                // Se registra en el log de la app (además del aviso) para poder diagnosticarlo después.
                RegistrarLog(ex);
                MessageBox.Show($"Error al cargar las anotaciones: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ------------------------------------------------------------------
        //  Agregar / guardar edición
        // ------------------------------------------------------------------

        private async void BtnAgregarNota_Click(object sender, RoutedEventArgs e)
        {
            if (_guardando) return;

            if (_clienteId <= 0)
            {
                MessageBox.Show("No hay un cliente seleccionado para registrar la nota.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string texto = txtNuevaAnotacion.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(texto))
            {
                MessageBox.Show("Escriba el texto de la nota antes de guardar.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtNuevaAnotacion.Focus();
                return;
            }

            string tipo = TiposAnotacion.Normalizar(cmbTipoNota.SelectedItem as string);

            _guardando = true;
            btnAgregarNota.IsEnabled = false;
            try
            {
                await Helpers.SafeAsync.RunAsync(async () =>
                {
                    if (_notaEnEdicion != null)
                        await GuardarEdicionAsync(_notaEnEdicion.Id, texto, tipo);
                    else
                        await AgregarAsync(texto, tipo);
                }, "Anotaciones");
            }
            finally
            {
                _guardando = false;
                btnAgregarNota.IsEnabled = true;
                txtNuevaAnotacion.Focus();
            }
        }

        private async Task AgregarAsync(string texto, string tipo)
        {
            var dto = new CreateAnotacionDto
            {
                IdCliente = _clienteId,
                Texto = texto,
                FechaRegistro = DateTime.Now,
                Tipo = tipo
            };

            Debug.WriteLine($"[{OrigenLog}] Guardando nota {tipo} para cliente {_clienteId} ({texto.Length} caracteres).");
            var res = await _anotacionController.AgregarAnotacionAsync(dto);
            if (res != null && res.Success)
            {
                Debug.WriteLine($"[{OrigenLog}] Nota guardada con id {res.Data}.");
                LimpiarFormulario();
                await CargarAnotacionesAsync();
            }
            else
            {
                string mensaje = ArmarMensajeError(res);
                Debug.WriteLine($"[{OrigenLog}] No se guardó la nota: {mensaje.Replace("\n", " | ")}");
                MessageBox.Show(mensaje, "Validación / Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async Task GuardarEdicionAsync(int id, string texto, string tipo)
        {
            var dto = new UpdateAnotacionDto { Id = id, Texto = texto, Tipo = tipo };

            Debug.WriteLine($"[{OrigenLog}] Editando nota {id}: {tipo}.");
            var res = await _anotacionController.EditarAnotacionAsync(dto);
            if (res != null && res.Success)
            {
                SalirDeEdicion();
                await CargarAnotacionesAsync();
            }
            else
            {
                string mensaje = ArmarMensajeError(res, "No se pudo editar la anotación.");
                Debug.WriteLine($"[{OrigenLog}] No se editó la nota {id}: {mensaje.Replace("\n", " | ")}");
                MessageBox.Show(mensaje, "Validación / Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ------------------------------------------------------------------
        //  Editar / borrar desde la grilla
        // ------------------------------------------------------------------

        private void BtnEditarNota_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is not AnotacionDto nota) return;

            _notaEnEdicion = nota;
            txtNuevaAnotacion.Text = nota.Texto;
            cmbTipoNota.SelectedItem = TiposAnotacion.Normalizar(nota.Tipo);

            grpNota.Header = $"EDITAR NOTA DEL {nota.FechaRegistro:dd/MM/yyyy HH:mm}";
            lblBtnAgregarNota.Text = "Guardar cambios";
            glyphAgregarNota.Text = ""; // Guardar
            btnCancelarEdicionNota.Visibility = Visibility.Visible;

            txtNuevaAnotacion.Focus();
            txtNuevaAnotacion.CaretIndex = txtNuevaAnotacion.Text.Length;
            Debug.WriteLine($"[{OrigenLog}] Editando nota {nota.Id}.");
        }

        private void BtnCancelarEdicionNota_Click(object sender, RoutedEventArgs e) => SalirDeEdicion();

        private async void BtnBorrarNota_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is not AnotacionDto nota) return;

            var confirma = MessageBox.Show(
                $"¿Borrar esta nota del {nota.FechaRegistro:dd/MM/yyyy HH:mm}?\n\n\"{AnotacionesHelper.Resumen(nota.Texto)}\"\n\n" +
                "La nota deja de mostrarse, pero queda guardada en la base de datos.",
                "Borrar nota", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (confirma != MessageBoxResult.Yes) return;

            await Helpers.SafeAsync.RunAsync(async () =>
            {
                var res = await _anotacionController.EliminarAnotacionAsync(nota.Id);
                if (res != null && res.Success)
                {
                    Debug.WriteLine($"[{OrigenLog}] Nota {nota.Id} borrada.");
                    if (_notaEnEdicion?.Id == nota.Id) SalirDeEdicion();
                    await CargarAnotacionesAsync();
                }
                else
                {
                    string mensaje = res?.Message ?? "No se pudo borrar la anotación.";
                    Debug.WriteLine($"[{OrigenLog}] No se borró la nota {nota.Id}: {mensaje}");
                    MessageBox.Show(mensaje, "Borrar nota", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }, "Anotaciones");
        }

        // ------------------------------------------------------------------
        //  Estado del formulario
        // ------------------------------------------------------------------

        private void SalirDeEdicion()
        {
            _notaEnEdicion = null;
            grpNota.Header = "AGREGAR NOTA";
            lblBtnAgregarNota.Text = "Agregar Nota";
            glyphAgregarNota.Text = ""; // Agregar
            btnCancelarEdicionNota.Visibility = Visibility.Collapsed;
            LimpiarFormulario();
        }

        private void LimpiarFormulario()
        {
            txtNuevaAnotacion.Clear();
            cmbTipoNota.SelectedItem = TiposAnotacion.General;
        }

        /// <summary>
        /// Arma el texto que se muestra cuando no se pudo guardar una nota: el mensaje general
        /// y, debajo, cada error de validación como viñeta. Es estático y público para poder
        /// testearlo sin instanciar la ventana.
        /// </summary>
        public static string ArmarMensajeError(OperationResult<int>? res)
            => ArmarMensaje(res?.Message, res?.Errors, "No se pudo agregar la anotación.");

        /// <summary>Igual que el anterior, para resultados de edición o borrado.</summary>
        public static string ArmarMensajeError(OperationResult<bool>? res, string porDefecto)
            => ArmarMensaje(res?.Message, res?.Errors, porDefecto);

        private static string ArmarMensaje(string? mensaje, List<string>? errores, string porDefecto)
        {
            string encabezado = string.IsNullOrWhiteSpace(mensaje) ? porDefecto : mensaje;
            var lista = errores?.Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
            if (lista == null || lista.Count == 0) return encabezado;
            return encabezado + "\n• " + string.Join("\n• ", lista);
        }

        private static void RegistrarLog(Exception ex)
        {
            Debug.WriteLine($"[{OrigenLog}] Excepción: {ex}");
            try
            {
                GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, OrigenLog);
            }
            catch
            {
                // El log nunca debe tapar el error original.
            }
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            // Esc mientras se edita: primero cancela la edición, no cierra la ventana.
            if (_notaEnEdicion != null)
            {
                SalirDeEdicion();
                return;
            }
            Close();
        }
    }
}
