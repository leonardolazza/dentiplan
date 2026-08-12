using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BudgetManager;
using BudgetManager.Controllers.Interfaces;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-019: el grafico de ingresos no debe re-consultar la DB en cada resize.
    /// Cargar datos (GetIngresosPorMesAsync) y dibujar deben estar separados: el resize
    /// solo redibuja usando los datos ya cacheados.
    /// </summary>
    public class ReportesIngresosGraficoTests
    {
        private static ReportesIngresosWindow CrearVentana(IPagoController ctl)
        {
            // Objeto sin constructor: evita InitializeComponent / STA. Solo seteamos el controller.
            var win = (ReportesIngresosWindow)RuntimeHelpers.GetUninitializedObject(typeof(ReportesIngresosWindow));
            typeof(ReportesIngresosWindow)
                .GetField("_pagoController", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(win, ctl);
            return win;
        }

        private static void Invocar(ReportesIngresosWindow win, string metodo)
        {
            var m = typeof(ReportesIngresosWindow)
                .GetMethod(metodo, BindingFlags.NonPublic | BindingFlags.Instance)!;
            var task = (Task?)m.Invoke(win, null);
            task?.GetAwaiter().GetResult();
        }

        [Fact]
        public void RedibujarGrafico_varias_veces_no_reconsulta_el_controller()
        {
            var ctl = new StubPagoController();
            var win = CrearVentana(ctl);

            // Simula el flujo: carga inicial (consulta 1 vez) + N redibujos por resize.
            Invocar(win, "CargarDatosGraficoAsync");
            for (int i = 0; i < 20; i++)
                Invocar(win, "RedibujarGrafico");

            // La consulta solo debe haber ocurrido UNA vez (en la carga), no en cada redibujo.
            ctl.VecesGetIngresos.Should().Be(1,
                "el resize solo redibuja con datos cacheados, no re-consulta la DB");
        }
    }
}
