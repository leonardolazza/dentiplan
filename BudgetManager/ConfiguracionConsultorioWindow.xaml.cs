using System;
using System.Windows;
using Microsoft.Win32;
using BudgetManager.Models.Catalogos;

namespace BudgetManager
{
    /// <summary>
    /// Ventana para configurar los datos del consultorio (nombre, profesional, matrícula,
    /// dirección, teléfono, email y logo opcional) que se imprimen en los PDFs de DentiPlan.
    /// </summary>
    public partial class ConfiguracionConsultorioWindow : Window
    {
        public ConfiguracionConsultorioWindow()
        {
            InitializeComponent();
            CargarActual();
        }

        private void CargarActual()
        {
            var cfg = ConsultorioConfigService.Cargar();
            TxtNombreConsultorio.Text = cfg.NombreConsultorio;
            TxtProfesional.Text = cfg.ProfesionalTitular;
            TxtMatricula.Text = cfg.Matricula;
            TxtDireccion.Text = cfg.Direccion;
            TxtTelefono.Text = cfg.Telefono;
            TxtEmail.Text = cfg.Email;
            TxtLogoPath.Text = cfg.LogoPath;
        }

        private void BtnElegirLogo_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Filter = "Imágenes (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
                Title = "Seleccionar logo del consultorio"
            };
            if (ofd.ShowDialog() == true)
                TxtLogoPath.Text = ofd.FileName;
        }

        private void BtnQuitarLogo_Click(object sender, RoutedEventArgs e)
        {
            TxtLogoPath.Text = string.Empty;
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var cfg = new ConfiguracionConsultorio
                {
                    NombreConsultorio = TxtNombreConsultorio.Text?.Trim() ?? string.Empty,
                    ProfesionalTitular = TxtProfesional.Text?.Trim() ?? string.Empty,
                    Matricula = TxtMatricula.Text?.Trim() ?? string.Empty,
                    Direccion = TxtDireccion.Text?.Trim() ?? string.Empty,
                    Telefono = TxtTelefono.Text?.Trim() ?? string.Empty,
                    Email = TxtEmail.Text?.Trim() ?? string.Empty,
                    LogoPath = TxtLogoPath.Text?.Trim() ?? string.Empty
                };

                ConsultorioConfigService.Guardar(cfg);
                MessageBox.Show("Datos del consultorio guardados con éxito. Se aplicarán en todos los PDFs generados.",
                    "Configuración guardada", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo guardar la configuración del consultorio: {ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e) => Close();
    }
}
