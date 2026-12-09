using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Input;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Helpers
{
    /// <summary>Semáforo de los indicadores del encabezado.</summary>
    public enum EstadoIndicador { Ok, Atencion, Problema }

    /// <summary>
    /// Utilidades puras de UI que no dependen de estado de instancia.
    /// Extraídas de MainWindow para desacoplar lógica reutilizable del code-behind.
    /// </summary>
    public static class UiHelpers
    {
        private static readonly Regex DecimalInputRegex = new Regex("^[0-9.,]+$");

        /// <summary>
        /// Indica si la entrada de texto corresponde a un valor numérico decimal válido
        /// (dígitos y separadores punto o coma). No muta <paramref name="e"/>; el llamador
        /// decide qué hacer con el resultado.
        /// </summary>
        public static bool EsEntradaDecimalValida(string? text)
        {
            return text != null && DecimalInputRegex.IsMatch(text);
        }

        /// <summary>
        /// Controla la entrada de caracteres en los inputs numéricos, permitiendo
        /// únicamente dígitos y separadores decimales (punto y coma).
        /// </summary>
        public static void HandleDecimalPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !EsEntradaDecimalValida(e.Text);
        }

        /// <summary>
        /// Indica si un presupuesto coincide con los filtros de búsqueda (texto y DNI),
        /// comparando de forma insensible a mayúsculas/minúsculas sin asignaciones por celda
        /// (ID-014: evita el .ToLower() por cada celda en cada tecla).
        /// </summary>
        public static bool CoincideFiltro(PresupuestoDetalleDto item, string search, string searchDni)
        {
            if (item == null) return false;

            bool matchesText = string.IsNullOrEmpty(search) ||
                (item.Cliente != null && item.Cliente.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                (item.Descripcion != null && item.Descripcion.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                item.Id.ToString().Contains(search);

            bool matchesDni = string.IsNullOrEmpty(searchDni) ||
                (item.Dni != null && item.Dni.Contains(searchDni, StringComparison.OrdinalIgnoreCase));

            return matchesText && matchesDni;
        }
        /// o 0 si no hay coincidencia y la colección tiene al menos un item.
        /// Lógica pura, independiente del control WPF.
        /// </summary>
        public static int IndicePorTexto(System.Collections.IList items, string? text)
        {
            if (items == null) return -1;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] is ComboBoxItem item && item.Content != null && item.Content.ToString() == text)
                    return i;
            }
            return items.Count > 0 ? 0 : -1;
        }

        /// <summary>
        /// Selecciona en el ComboBox el item cuyo contenido coincide con <paramref name="text"/>.
        /// Si no hay coincidencia, selecciona el primer item.
        /// </summary>
        public static void SetComboBoxSelectedText(ComboBox? cmb, string? text)
        {
            if (cmb == null || cmb.Items == null) return;
            cmb.SelectedIndex = IndicePorTexto(cmb.Items, text);
        }

        /// <summary>
        /// Agrega una prestación del catálogo (o texto libre) a un presupuesto acumulando su
        /// arancel vigente al monto actual y añadiendo una línea de detalle en la descripción.
        /// Permite armar un presupuesto con múltiples prestaciones ("carrito" de tratamientos).
        /// </summary>
        public static (decimal NuevoMontoTotal, string NuevaDescripcion, string ResumenTratamiento) AcumularPrestacionEnPresupuesto(
            decimal montoActual,
            string? descripcionActual,
            string? resumenTratamientoActual,
            BudgetManager.Models.Catalogos.Tratamiento? prestacion,
            string? textoLibre = null)
        {
            string descPrevia = descripcionActual?.Trim() ?? string.Empty;
            string tratPrevio = resumenTratamientoActual?.Trim() ?? string.Empty;

            if (prestacion != null)
            {
                decimal precio = prestacion.ArancelVigente;
                decimal nuevoMonto = (montoActual > 0m ? montoActual : 0m) + precio;
                string linea = $"• {prestacion.Codigo} - {prestacion.Descripcion} ({DecimalExtensions.FormatMonto(precio)})";
                string nuevaDesc = string.IsNullOrEmpty(descPrevia)
                    ? linea
                    : $"{descPrevia}\n{linea}";

                string nuevoTrat = string.IsNullOrEmpty(tratPrevio) || tratPrevio == prestacion.TextoBusqueda
                    ? prestacion.TextoBusqueda
                    : (tratPrevio.StartsWith("Plan integral", StringComparison.OrdinalIgnoreCase)
                        ? tratPrevio
                        : $"Plan integral ({tratPrevio} + otros)");

                return (nuevoMonto, nuevaDesc, nuevoTrat);
            }

            string libre = textoLibre?.Trim() ?? string.Empty;
            if (!string.IsNullOrEmpty(libre))
            {
                string linea = $"• {libre}";
                string nuevaDesc = string.IsNullOrEmpty(descPrevia)
                    ? linea
                    : $"{descPrevia}\n{linea}";
                string nuevoTrat = string.IsNullOrEmpty(tratPrevio) ? libre : tratPrevio;
                return (montoActual, nuevaDesc, nuevoTrat);
            }

            return (montoActual, descPrevia, tratPrevio);
        }

        /// <summary>
        /// Recalcula el monto de un presupuesto vencido usando los aranceles vigentes actuales del nomenclador.
        /// Primero intenta detectar líneas de detalle con códigos (ej. "• 03.01 - ..."); si no hay,
        /// interpreta el campo Tratamiento principal. Devuelve (exito, nuevoMonto, nuevaDescripcion).
        /// </summary>
        public static (bool Recalculado, decimal NuevoMonto, string NuevaDescripcion) RecalcularPresupuestoConArancelesVigentes(
            string? tratamientoActual,
            string? descripcionActual)
        {
            string desc = descripcionActual ?? string.Empty;
            var lineas = desc.Replace("\r", "").Split('\n');
            decimal sumaLineas = 0m;
            int coincidencias = 0;
            var nuevasLineas = new System.Collections.Generic.List<string>(lineas.Length);

            foreach (var linea in lineas)
            {
                string trimmed = linea.Trim();
                string sinVineta = trimmed.StartsWith("•") ? trimmed.TrimStart('•').Trim() : trimmed;
                int guion = sinVineta.IndexOf(" - ", StringComparison.Ordinal);
                if (guion > 0)
                {
                    string codigo = sinVineta[..guion].Trim();
                    var trat = BudgetManager.Models.Catalogos.CatalogoTratamientos.PorCodigo(codigo);
                    if (trat != null)
                    {
                        decimal precio = trat.ArancelVigente;
                        sumaLineas += precio;
                        coincidencias++;
                        nuevasLineas.Add($"• {trat.Codigo} - {trat.Descripcion} ({DecimalExtensions.FormatMonto(precio)})");
                        continue;
                    }
                }
                nuevasLineas.Add(linea);
            }

            if (coincidencias > 0)
            {
                return (true, sumaLineas, string.Join("\n", nuevasLineas));
            }

            var unico = BudgetManager.Models.Catalogos.CatalogoTratamientos.Interpretar(tratamientoActual);
            if (unico != null)
            {
                return (true, unico.ArancelVigente, desc);
            }

            return (false, 0m, desc);
        }

        /// <summary>
        /// Fechas sugeridas del plan de pagos: la seña hoy y cada cuota el mismo día de los
        /// meses siguientes (8/12 -> 8/1, 8/2, 8/3). Antes se sumaban 30/60/90 días y el día
        /// de vencimiento se corría. AddMonths ajusta solo los fines de mes (31/1 -> 28/2).
        /// </summary>
        /// <summary>
        /// Texto corto para el indicador del último backup: "nunca", "hoy 14:30", "ayer 18:02"
        /// o "05/12/2026 09:15".
        /// </summary>
        public static string TextoUltimoBackup(DateTime? ultimo, DateTime ahora)
        {
            if (ultimo == null) return "nunca";
            var u = ultimo.Value;
            if (u.Date == ahora.Date) return $"hoy {u:HH:mm}";
            if (u.Date == ahora.Date.AddDays(-1)) return $"ayer {u:HH:mm}";
            return u.ToString("dd/MM/yyyy HH:mm");
        }

        /// <summary>
        /// Color del indicador de backup: Ok si el último tiene menos de 24 h, Atención si es más
        /// viejo, Problema si nunca se hizo o si el último intento automático falló.
        /// </summary>
        public static EstadoIndicador EstadoBackup(DateTime? ultimo, DateTime ahora, bool ultimoIntentoFallo)
        {
            if (ultimoIntentoFallo || ultimo == null) return EstadoIndicador.Problema;
            return ahora - ultimo.Value <= TimeSpan.FromHours(24) ? EstadoIndicador.Ok : EstadoIndicador.Atencion;
        }

        /// <summary>Fecha para el saludo del encabezado: "Martes 8 de diciembre de 2026".</summary>
        public static string TextoFechaLarga(DateTime fecha)
        {
            var texto = fecha.ToString("dddd d 'de' MMMM 'de' yyyy", new System.Globalization.CultureInfo("es-AR"));
            return texto.Length == 0 ? texto : char.ToUpper(texto[0]) + texto.Substring(1);
        }

        public static DateTime[] CalcularVencimientosPlan(DateTime desde)
        {
            var d = desde.Date;
            return new[] { d, d.AddMonths(1), d.AddMonths(2), d.AddMonths(3) };
        }
    }
}
