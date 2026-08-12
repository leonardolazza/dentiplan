using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using BudgetManager;
using BudgetManager.Helpers;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-017: LeerDatosPdf debe parsear montos en formato es-AR ("1.234,56") usando
    /// DecimalExtensions.ParseMonto, NO Replace(",".") + TryParse(InvariantCulture) que
    /// rompe el agrupador de miles y deja el monto en $0,00.
    /// Se testea sobre un MainWindow no inicializado (sin STA/InitializeComponent): el método
    /// solo lee los TextBox, por lo que los seteamos por reflection de forma determinística.
    /// </summary>
    public class MainWindowPdfParseTests
    {
        private static MainWindow CrearVentanaConMontos(
            string montoTotal, string sena, string c1, string c2, string c3)
        {
            // Objeto sin constructor (evita InitializeComponent / STA).
            var win = (MainWindow)RuntimeHelpers.GetUninitializedObject(typeof(MainWindow));

            Set(win, "txtEditMonto", new TextBox { Text = montoTotal });
            Set(win, "txtEditPagoSenaMonto", new TextBox { Text = sena });
            Set(win, "txtEditPagoC1Monto", new TextBox { Text = c1 });
            Set(win, "txtEditPagoC2Monto", new TextBox { Text = c2 });
            Set(win, "txtEditPagoC3Monto", new TextBox { Text = c3 });
            Set(win, "txtEditValidezDias", new TextBox { Text = "15" });
            return win;
        }

        private static void Set(MainWindow win, string campo, object valor)
        {
            var f = typeof(MainWindow).GetField(campo,
                BindingFlags.NonPublic | BindingFlags.Instance)
                ?? throw new InvalidOperationException($"Campo no encontrado: {campo}");
            f.SetValue(win, valor);
        }

        [StaFact]
        public void LeerDatosPdf_monto_esAR_no_da_cero()
        {
            var win = CrearVentanaConMontos("1.234,56", "500,00", "300,00", "200,00", "234,56");

            var input = win.LeerDatosPdf();

            input.MontoTotal.Should().Be(1234.56m, "el agrupador de miles es-AR no debe romper el parseo");
            input.Cuotas.Should().HaveCount(4);
            input.Cuotas[0].Monto.Should().Be(500m);
            input.Cuotas[1].Monto.Should().Be(300m);
            input.Cuotas[2].Monto.Should().Be(200m);
            input.Cuotas[3].Monto.Should().Be(234.56m);
        }

        [StaFact]
        public void LeerDatosPdf_monto_grande_con_miles()
        {
            var win = CrearVentanaConMontos("500.000,00", "0,00", "0,00", "0,00", "0,00");

            var input = win.LeerDatosPdf();

            input.MontoTotal.Should().Be(500000m);
            input.Cuotas[0].Monto.Should().Be(0m);
        }

        [StaFact]
        public void LeerDatosPdf_monto_sin_separador_miles()
        {
            var win = CrearVentanaConMontos("2500,30", "0,00", "0,00", "0,00", "0,00");

            var input = win.LeerDatosPdf();

            input.MontoTotal.Should().Be(2500.30m);
        }
    }
}
