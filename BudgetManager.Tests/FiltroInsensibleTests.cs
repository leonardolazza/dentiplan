using System.IO;
using BudgetManager.Helpers;
using BudgetManager.Models.DTOs;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-014: el filtro de la lista debe comparar insensible a mayúsculas/minúsculas sin
    /// asignaciones por celda (sin .ToLower() por cada fila en cada tecla).
    /// También verifica que las ventanas XAML usen la paleta clara para fondo y letras.
    /// </summary>
    public class FiltroInsensibleTests
    {
        private static PresupuestoDetalleDto Item(string cliente, string descripcion, string dni, int id = 1)
            => new() { Id = id, Cliente = cliente, Descripcion = descripcion, Dni = dni };

        [Fact]
        public void CoincideFiltro_ignora_mayusculas()
        {
            var item = Item("Juan Perez", "Ortodoncia", "30111222");
            UiHelpers.CoincideFiltro(item, "juan", "").Should().BeTrue();
            UiHelpers.CoincideFiltro(item, "ORTODONCIA", "").Should().BeTrue();
            UiHelpers.CoincideFiltro(item, "JUAN PEREZ", "").Should().BeTrue();
            UiHelpers.CoincideFiltro(item, "", "30111222").Should().BeTrue();
        }

        [Fact]
        public void CoincideFiltro_no_coincide_cuando_no_hay_match()
        {
            var item = Item("Ana", "Limpieza", "20");
            UiHelpers.CoincideFiltro(item, "zzz", "").Should().BeFalse();
            UiHelpers.CoincideFiltro(item, "", "99").Should().BeFalse();
        }

        [Fact]
        public void CoincideFiltro_busqueda_vacia_coincide_todo()
        {
            var item = Item("X", "Y", "Z", 7);
            UiHelpers.CoincideFiltro(item, "", "").Should().BeTrue();
            UiHelpers.CoincideFiltro(item, "7", "").Should().BeTrue("el id también se filtra");
        }

        [Theory]
        [InlineData("MainWindow.xaml")]
        [InlineData("AnotacionesDetalleWindow.xaml")]
        [InlineData("EditorArancelesWindow.xaml")]
        [InlineData("ReportesIngresosWindow.xaml")]
        public void Ventanas_usan_tema_claro_para_fondo_y_letras(string archivoXaml)
        {
            var raiz = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            var contenido = File.ReadAllText(Path.Combine(raiz, "BudgetManager", archivoXaml));

            contenido.Should().NotContain("Background=\"#0f172a\"", "el fondo oscuro #0f172a fue reemplazado por un tema más claro");
            contenido.Should().NotContain("Background=\"#1e293b\"", "el fondo secundario oscuro #1e293b fue reemplazado por un tema más claro");
            contenido.Should().Contain("Background=\"#f1f5f9\"", "la ventana debe usar un fondo claro");
            contenido.Should().Contain("Foreground=\"#0f172a\"", "las letras principales deben ser oscuras y legibles sobre el fondo claro");
        }
    }
}
