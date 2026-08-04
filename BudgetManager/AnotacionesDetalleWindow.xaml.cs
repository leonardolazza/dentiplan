using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using BudgetManager.Controllers.Interfaces;
using BudgetManager.Models.DTOs;

namespace BudgetManager
{
    /// <summary>
    /// Ventana de detalle para ver (y agregar) las anotaciones / historial de un cliente,
    /// sin depender de la pestaña de edición del presupuesto.
    /// </summary>
    public partial class AnotacionesDetalleWindow : Window
    {
        private readonly int _clienteId;
        private readonly IAnotacionController _anotacionController;

        public AnotacionesDetalleWindow(int clienteId, string nombreCliente, IAnotacionController anotacionController)
        {
            InitializeComponent();
            _clienteId = clienteId;
            _anotacionController = anotacionController ?? throw new ArgumentNullException(nameof(anotacionController));

            lblCliente.Text = string.IsNullOrWhiteSpace(nombreCliente)
                ? $"Cliente #{clienteId}"
                : nombreCliente;
            Title = string.IsNullOrWhiteSpace(nombreCliente)
                ? $"Anotaciones - Cliente #{clienteId}"
                : $"Anotaciones - {nombreCliente}";

            Loaded += AnotacionesDetalleWindow_Loaded;
        }

        private async void AnotacionesDetalleWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await CargarAnotacionesAsync();
        }

        private async Task CargarAnotacionesAsync()
        {
            if (_clienteId <= 0)
            {
                dgvAnotaciones.ItemsSource = null;
                return;
            }

            try
            {
                var res = await _anotacionController.GetByClienteIdAsync(_clienteId);
                if (res != null && res.Success && res.Data != null)
                {
                    var lista = res.Data
                        .OrderByDescending(a => a.FechaRegistro)
                        .ToList();
                    dgvAnotaciones.ItemsSource = lista;
                }
                else
                {
                    dgvAnotaciones.ItemsSource = null;
                    if (res != null && !string.IsNullOrEmpty(res.Message))
                        MessageBox.Show(res.Message, "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar las anotaciones: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnAgregarNota_Click(object sender, RoutedEventArgs e)
        {
            if (_clienteId <= 0)
            {
                MessageBox.Show("No hay un cliente seleccionado para registrar la nota.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string texto = txtNuevaAnotacion?.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(texto))
            {
                MessageBox.Show("Escriba el texto de la nota antes de agregar.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dto = new CreateAnotacionDto
            {
                IdCliente = _clienteId,
                Texto = texto,
                FechaRegistro = DateTime.Now
            };

            try
            {
                var res = await _anotacionController.AgregarAnotacionAsync(dto);
                if (res != null && res.Success)
                {
                    if (txtNuevaAnotacion != null) txtNuevaAnotacion.Clear();
                    await CargarAnotacionesAsync();
                }
                else
                {
                    string mensaje = (res != null && res.Errors.Count > 0)
                        ? string.Join("\n• ", res.Errors.Prepend(res.Message))
                        : (res?.Message ?? "No se pudo agregar la anotación.");
                    MessageBox.Show(mensaje, "Validación / Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al agregar la anotación: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
