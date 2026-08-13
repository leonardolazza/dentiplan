using System.IO;
using BudgetManager;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Verifica el pedido de UI: en el editor de aranceles se quitó el botón "Cerrar" de la
    /// barra inferior; el cierre queda a cargo de la X del título (que conserva la confirmación
    /// de cambios sin guardar). Los demás controles (buscador, grilla, botón Guardar) siguen.
    /// Se lee el .xaml como archivo (no se instancia WPF, porque el pack URI del Icon no
    /// resuelve fuera del ejecutable real).
    /// </summary>
    [Collection("ErrorLogCompartido")]
    public class EditorArancelesSinBotonCerrarTests
    {
        private static string Xaml
        {
            get
            {
                // El test corre desde bin/Debug; subimos dos niveles para hallar la raíz
                // del repo y leemos el .xaml del proyecto BudgetManager.
                var raiz = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
                return File.ReadAllText(Path.Combine(raiz, "BudgetManager", "EditorArancelesWindow.xaml"));
            }
        }

        [Fact]
        public void El_xaml_no_declara_boton_Cerrar()
        {
            var xaml = Xaml;
            xaml.Should().NotContain("BtnCerrar",
                "el botón Cerrar se quitó de la barra del editor de aranceles");
            xaml.Should().NotContain("Click=\"BtnCerrar_Click\"",
                "no debe quedar la suscripción del handler en el XAML");
        }

        [Fact]
        public void El_boton_Guardar_y_el_buscador_siguen()
        {
            var xaml = Xaml;
            xaml.Should().Contain("BtnGuardar");
            xaml.Should().Contain("Buscador");
        }

        [Fact]
        public void El_handler_esta_disponible_para_la_X_de_la_ventana()
        {
            // El code-behind conserva BtnCerrar_Click para que la X del título cierre con
            // confirmación. No debe haberse borrado del .cs.
            typeof(EditorArancelesWindow)
                .GetMethod("BtnCerrar_Click", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Should().NotBeNull("la X de la ventana sigue usando BtnCerrar_Click para cerrar con confirmación");
        }
    }
}
