using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using BudgetManager;
using BudgetManager.Models.Catalogos;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// ID-018: el editor de aranceles debe (a) rechazar precios negativos, (b) NO mutar el
    /// diccionario global compartido si la escritura a disco falla, y (c) advertir al cerrar
    /// si hay cambios sin guardar.
    /// </summary>
    [Collection("ErrorLogCompartido")]
    public class EditorArancelesTests : IDisposable
    {
        private readonly string _tempPath;

        public EditorArancelesTests()
        {
            _tempPath = Path.Combine(Path.GetTempPath(), $"aranceles_editor_{Guid.NewGuid():N}.json");
            // Asegura que el archivo exista para los tests que persisten de verdad (sin hook).
            File.WriteAllText(_tempPath, "{}");
            CatalogoTratamientos.CargarOverrides(_tempPath);
        }

        public void Dispose()
        {
            // Limpia el hook escribiendo null vía reflection (es internal).
            SetStatic(typeof(CatalogoTratamientos), "GuardarOverridesHook", null);
            CatalogoTratamientos.Overrides.Clear();
            if (File.Exists(_tempPath)) File.Delete(_tempPath);
        }

        private static Type FilaT =>
            typeof(EditorArancelesWindow).GetNestedType("FilaArancel", BindingFlags.NonPublic | BindingFlags.Public)!;

        private EditorArancelesWindow CrearVentanaConFilas(
            List<(string Codigo, decimal Precio, decimal PrecioBase)> filas, MessageBoxResult respuestaCerrar = MessageBoxResult.OK)
        {
            var win = (EditorArancelesWindow)RuntimeHelpers.GetUninitializedObject(typeof(EditorArancelesWindow));
            var lista = (System.Collections.IList)Activator.CreateInstance(
                typeof(List<>).MakeGenericType(FilaT)!)!;

            foreach (var f in filas)
            {
                var fila = Activator.CreateInstance(FilaT)!;
                FilaT.GetProperty("Codigo")!.SetValue(fila, f.Codigo);
                FilaT.GetProperty("Precio")!.SetValue(fila, f.Precio);
                FilaT.GetProperty("PrecioBase")!.SetValue(fila, f.PrecioBase);
                lista.Add(fila);
            }

            typeof(EditorArancelesWindow)
                .GetField("_filas", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(win, lista);

            // Stub de MessageBox para no requerir STA.
            typeof(EditorArancelesWindow)
                .GetProperty("MostrarMensaje", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(win, new Func<string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult>(
                    (_, _, _, _) => respuestaCerrar));
            return win;
        }

        private static object? Invocar(EditorArancelesWindow win, string metodo)
        {
            var m = typeof(EditorArancelesWindow)
                .GetMethod(metodo, BindingFlags.NonPublic | BindingFlags.Instance)!;
            // Los métodos bajo test no reciben argumentos; pasar null (no un array vacío)
            // evita TargetParameterCountException en métodos sin parámetros.
            return m.GetParameters().Length == 0
                ? m.Invoke(win, null)
                : m.Invoke(win, new object?[] { null, null });
        }

        private static void SetStatic(Type t, string miembro, object? valor)
        {
            // El hook puede ser campo o propiedad; probamos ambos.
            var prop = t.GetProperty(miembro, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
            if (prop != null) { prop.SetValue(null, (object?)valor); return; }
            t.GetField(miembro, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public)!
                .SetValue(null, (object?)valor);
        }

        [Fact]
        public void TienePreciosNegativos_detecta_negativo()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", 100m, 90m), ("02.05", -50m, 60m) });
            Invocar(win, "TienePreciosNegativos").Should().Be(true);
        }

        [Fact]
        public void TienePreciosNegativos_sin_negativos_devuelve_false()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", 100m, 90m) });
            Invocar(win, "TienePreciosNegativos").Should().Be(false);
        }

        [Fact]
        public void CalcularOverrides_solo_las_filas_distintas_al_base()
        {
            var win = CrearVentanaConFilas(new()
            {
                ("01.01", 100m, 90m),
                ("02.05", 60m, 60m),
                ("03.01", 0m, 0m),
            });
            var ov = (Dictionary<string, decimal>)Invocar(win, "CalcularOverrides")!;
            ov.Should().ContainKey("01.01");
            ov["01.01"].Should().Be(100m);
            ov.Should().NotContainKey("02.05");
            ov.Should().NotContainKey("03.01");
        }

        [Fact]
        public void HayCambiosSinGuardar_true_si_alguna_fila_distinta()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", 100m, 90m) });
            Invocar(win, "HayCambiosSinGuardar").Should().Be(true);
        }

        [Fact]
        public void HayCambiosSinGuardar_false_si_todas_iguales_al_base()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", 90m, 90m) });
            Invocar(win, "HayCambiosSinGuardar").Should().Be(false);
        }

        [Fact]
        public void HayCambiosSinGuardar_false_tras_guardar_override_y_true_si_vuelve_a_editarse()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", 120m, 90m) });

            // Antes de guardar difiere del vigente (90) -> hay cambios sin guardar
            Invocar(win, "HayCambiosSinGuardar").Should().Be(true);

            // Al guardar, el override queda persistido en CatalogoTratamientos.Overrides
            Invocar(win, "BtnGuardar_Click");
            CatalogoTratamientos.Overrides["01.01"].Should().Be(120m);

            // Tras guardar, ya no hay cambios sin guardar aunque difiera del PrecioBase
            Invocar(win, "HayCambiosSinGuardar").Should().Be(false,
                "un precio ya guardado en Overrides no es un cambio pendiente de guardar");
        }

        [Fact]
        public void BtnGuardar_precio_negativo_no_muta_global()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", -5m, 90m) });
            Invocar(win, "BtnGuardar_Click");
            CatalogoTratamientos.Overrides.Should().BeEmpty("un precio negativo no debe persistirse");
        }

        [Fact]
        public void BtnGuardar_fallo_de_IO_no_muta_el_global()
        {
            SetStatic(typeof(CatalogoTratamientos), "GuardarOverridesHook",
                new Action<string>(_ => throw new IOException("disco lleno")));

            var win = CrearVentanaConFilas(new() { ("01.01", 100m, 90m) });
            Invocar(win, "BtnGuardar_Click");

            CatalogoTratamientos.Overrides.Should().BeEmpty(
                "si la escritura falla, el diccionario global no debe quedar con precios a medias");
        }

        [Fact]
        public void BtnGuardar_exito_muta_el_global()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", 100m, 90m) });
            Invocar(win, "BtnGuardar_Click");

            CatalogoTratamientos.Overrides.Should().ContainKey("01.01");
            CatalogoTratamientos.Overrides["01.01"].Should().Be(100m);
        }

        [Fact]
        public void BtnCerrar_con_cambios_y_No_no_persiste()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", 100m, 90m) }, MessageBoxResult.No);

            bool guardo = false;
            SetStatic(typeof(CatalogoTratamientos), "GuardarOverridesHook", new Action<string>(_ => guardo = true));

            Invocar(win, "BtnCerrar_Click");

            guardo.Should().BeFalse("responder No al cerrar no debe persistir cambios");
            CatalogoTratamientos.Overrides.Should().BeEmpty();
        }

        [Fact]
        public void AplicarPorcentaje_aumenta_todos_y_redondea_al_multiplo_indicado()
        {
            var win = CrearVentanaConFilasConCapitulo(new()
            {
                ("01.01", "CONSULTAS", 45941m, 45941m),
                ("03.01", "ENDODONCIA", 166346m, 166346m)
            });

            // +10% con redondeo a múltiplo de $100:
            // 45941 * 1.10 = 50535.1 -> redondeado a múltiplo de 100 = 50500
            // 166346 * 1.10 = 182980.6 -> redondeado a múltiplo de 100 = 183000
            int mod = win.AplicarPorcentaje(10m, "Todos", 100m);

            mod.Should().Be(2);
            var ov = (Dictionary<string, decimal>)Invocar(win, "CalcularOverrides")!;
            ov["01.01"].Should().Be(50500m);
            ov["03.01"].Should().Be(183000m);
        }

        [Fact]
        public void AplicarPorcentaje_filtra_por_capitulo_y_RestaurarPreciosBase_vuelve_al_base()
        {
            var win = CrearVentanaConFilasConCapitulo(new()
            {
                ("01.01", "CONSULTAS", 1000m, 1000m),
                ("03.01", "ENDODONCIA", 2000m, 2000m)
            });

            // Aumentar +25% solo al capítulo ENDODONCIA
            int mod = win.AplicarPorcentaje(25m, "ENDODONCIA", 0m);
            mod.Should().Be(1);

            var ov = (Dictionary<string, decimal>)Invocar(win, "CalcularOverrides")!;
            ov.Should().NotContainKey("01.01", "CONSULTAS no debía modificarse");
            ov["03.01"].Should().Be(2500m);

            // Restaurar precios base devuelve las filas modificadas a su PrecioBase
            int rest = win.RestaurarPreciosBase("Todos");
            rest.Should().Be(1);
            ((Dictionary<string, decimal>)Invocar(win, "CalcularOverrides")!).Should().BeEmpty();
        }

        private EditorArancelesWindow CrearVentanaConFilasConCapitulo(
            List<(string Codigo, string Capitulo, decimal Precio, decimal PrecioBase)> filas)
        {
            var win = (EditorArancelesWindow)RuntimeHelpers.GetUninitializedObject(typeof(EditorArancelesWindow));
            var lista = (System.Collections.IList)Activator.CreateInstance(
                typeof(List<>).MakeGenericType(FilaT)!)!;

            foreach (var f in filas)
            {
                var fila = Activator.CreateInstance(FilaT)!;
                FilaT.GetProperty("Codigo")!.SetValue(fila, f.Codigo);
                FilaT.GetProperty("Capitulo")!.SetValue(fila, f.Capitulo);
                FilaT.GetProperty("Precio")!.SetValue(fila, f.Precio);
                FilaT.GetProperty("PrecioBase")!.SetValue(fila, f.PrecioBase);
                lista.Add(fila);
            }

            typeof(EditorArancelesWindow)
                .GetField("_filas", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(win, lista);

            return win;
        }
    }
}
