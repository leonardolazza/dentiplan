using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Input;
using BudgetManager.Models.DTOs;

namespace BudgetManager.Helpers
{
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
    }
}
