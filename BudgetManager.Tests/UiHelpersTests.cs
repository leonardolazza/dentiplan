using System.Windows.Controls;
using BudgetManager.Helpers;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Verifica las utilidades puras extraídas de MainWindow a UiHelpers.
    /// No requieren BD ni UI real: son lógica determinista.
    /// </summary>
    public class UiHelpersTests
    {
        [Theory]
        [InlineData("123", true)]           // solo dígitos -> válido
        [InlineData("12.34", true)]         // punto decimal -> válido
        [InlineData("12,34", true)]         // coma decimal -> válido
        [InlineData("1,2.3", true)]         // mezcla -> válido
        [InlineData("12a", false)]          // letra -> inválido
        [InlineData("1-2", false)]          // guión -> inválido
        [InlineData("", false)]             // vacío -> inválido
        [InlineData(null, false)]           // nulo -> inválido
        public void EsEntradaDecimalValida_reconoce_numericos(string? input, bool expected)
        {
            UiHelpers.EsEntradaDecimalValida(input).Should().Be(expected);
        }

        [StaTheory]
        [InlineData("Transferencia", 1)]
        [InlineData("Efectivo", 0)]
        [InlineData("Cheque", 0)]           // sin coincidencia -> primer item
        public void IndicePorTexto_selecciona_correctamente(string text, int expectedIdx)
        {
            var items = new System.Collections.Generic.List<object>
            {
                new ComboBoxItem { Content = "Efectivo" },
                new ComboBoxItem { Content = "Transferencia" }
            };

            UiHelpers.IndicePorTexto(items, text).Should().Be(expectedIdx);
        }

        [StaFact]
        public void IndicePorTexto_lista_nula_devuelve_menos_uno()
        {
            UiHelpers.IndicePorTexto(null!, "x").Should().Be(-1);
        }

        [StaFact]
        public void SetComboBoxSelectedText_selecciona_item_existente()
        {
            var cmb = new ComboBox
            {
                Items = { new ComboBoxItem { Content = "Efectivo" }, new ComboBoxItem { Content = "Transferencia" } }
            };

            UiHelpers.SetComboBoxSelectedText(cmb, "Transferencia");

            cmb.SelectedIndex.Should().Be(1);
        }

        [StaFact]
        public void SetComboBoxSelectedText_sin_coincidencia_cae_en_primer_item()
        {
            var cmb = new ComboBox
            {
                Items = { new ComboBoxItem { Content = "Efectivo" }, new ComboBoxItem { Content = "Transferencia" } }
            };

            UiHelpers.SetComboBoxSelectedText(cmb, "Cheque");

            cmb.SelectedIndex.Should().Be(0);
        }

        [StaFact]
        public void SetComboBoxSelectedText_combo_nulo_no_lanza()
        {
            var act = () => UiHelpers.SetComboBoxSelectedText(null, "x");
            act.Should().NotThrow();
        }
    }
}
