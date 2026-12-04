using System;
using System.IO;
using System.Text.Json;

namespace BudgetManager.Models.Catalogos
{
    /// <summary>
    /// Datos configurables del consultorio odontológico que se imprimen en el encabezado y pie
    /// de los documentos PDF (Presupuesto, Recibo de Pago, Historia Clínica y Reporte de Ingresos).
    /// Se persiste en %LocalAppData%\DentiPlan\consultorio.json.
    /// </summary>
    public class ConfiguracionConsultorio
    {
        public string NombreConsultorio { get; set; } = string.Empty;
        public string ProfesionalTitular { get; set; } = string.Empty;
        public string Matricula { get; set; } = string.Empty;
        public string Direccion { get; set; } = string.Empty;
        public string Telefono { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string LogoPath { get; set; } = string.Empty;

        /// <summary>Indica si hay al menos un dato de consultorio cargado para mostrar en los PDF.</summary>
        public bool TieneDatos =>
            !string.IsNullOrWhiteSpace(NombreConsultorio) ||
            !string.IsNullOrWhiteSpace(ProfesionalTitular) ||
            !string.IsNullOrWhiteSpace(Matricula) ||
            !string.IsNullOrWhiteSpace(Direccion) ||
            !string.IsNullOrWhiteSpace(Telefono) ||
            !string.IsNullOrWhiteSpace(Email);

        /// <summary>
        /// Construye una línea compacta de datos de contacto/dirección para el encabezado o pie de los PDF.
        /// </summary>
        public string ResumenContacto()
        {
            var partes = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrWhiteSpace(ProfesionalTitular))
            {
                string prof = ProfesionalTitular.Trim();
                if (!string.IsNullOrWhiteSpace(Matricula))
                    prof += $" (Mat. {Matricula.Trim()})";
                partes.Add(prof);
            }
            else if (!string.IsNullOrWhiteSpace(Matricula))
            {
                partes.Add($"Mat. {Matricula.Trim()}");
            }

            if (!string.IsNullOrWhiteSpace(Direccion)) partes.Add(Direccion.Trim());
            if (!string.IsNullOrWhiteSpace(Telefono)) partes.Add($"Tel: {Telefono.Trim()}");
            if (!string.IsNullOrWhiteSpace(Email)) partes.Add(Email.Trim());
            return string.Join(" · ", partes);
        }
    }

    /// <summary>
    /// Servicio estático liviano para cargar y guardar <see cref="ConfiguracionConsultorio"/> en JSON.
    /// </summary>
    public static class ConsultorioConfigService
    {
        private static ConfiguracionConsultorio _actual = new();

        /// <summary>Configuración vigente en memoria.</summary>
        public static ConfiguracionConsultorio Actual => _actual;

        /// <summary>
        /// Carga la configuración desde la ruta indicada (o <see cref="AppPaths.ConsultorioJsonPath"/>).
        /// Si el archivo no existe o falla la lectura, devuelve una configuración vacía sin lanzar.
        /// </summary>
        public static ConfiguracionConsultorio Cargar(string? ruta = null)
        {
            string path = ruta ?? AppPaths.ConsultorioJsonPath;
            try
            {
                if (!File.Exists(path))
                {
                    _actual = new ConfiguracionConsultorio();
                    return _actual;
                }

                string json = File.ReadAllText(path);
                var leido = JsonSerializer.Deserialize<ConfiguracionConsultorio>(json);
                _actual = leido ?? new ConfiguracionConsultorio();
                return _actual;
            }
            catch (Exception ex)
            {
                GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, "ConsultorioConfig");
                _actual = new ConfiguracionConsultorio();
                return _actual;
            }
        }

        /// <summary>
        /// Persiste la configuración en JSON y actualiza <see cref="Actual"/>.
        /// </summary>
        public static void Guardar(ConfiguracionConsultorio config, string? ruta = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            string path = ruta ?? AppPaths.ConsultorioJsonPath;

            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
            _actual = config;
        }
    }
}
