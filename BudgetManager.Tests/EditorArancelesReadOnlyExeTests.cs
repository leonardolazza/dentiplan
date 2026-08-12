using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using BudgetManager;
using BudgetManager.Models.Catalogos;
using BudgetManager.Models;
using FluentAssertions;
using Xunit;

namespace BudgetManager.Tests
{
    /// <summary>
    /// Reproduce el BUG DEL CLIENTE de punta a punta, sin hooks: la app instalada en
    /// C:\Program Files deja aranceles.json junto al .exe en solo-lectura para el usuario
    /// comun. Al guardar, la escritura en esa ruta falla -> antes escapaba y el
    /// el GlobalExceptionHandler cerraba la app. Ahora debe caer al perfil (%LocalAppData%)
    /// y NO lanzar.
    /// </summary>
    [Collection("ErrorLogCompartido")]
    public class EditorArancelesReadOnlyExeTests : IDisposable
    {
        private readonly string _exeJson = AppPaths.ArancelesJson;       // junto al .exe del test
        private readonly string _perfilJson = AppPaths.ArancelesJsonUsuario;

        public EditorArancelesReadOnlyExeTests()
        {
            // Dejar el exe en solo-lectura para simular Program Files.
            File.WriteAllText(_exeJson, "{}");
            File.SetAttributes(_exeJson, FileAttributes.ReadOnly);
            if (File.Exists(_perfilJson)) File.Delete(_perfilJson);
            CatalogoTratamientos.Overrides.Clear();
        }

        public void Dispose()
        {
            // Restaurar permisos y limpiar.
            if (File.Exists(_exeJson))
            {
                File.SetAttributes(_exeJson, FileAttributes.Normal);
                File.Delete(_exeJson);
            }
            if (File.Exists(_perfilJson)) File.Delete(_perfilJson);
            CatalogoTratamientos.Overrides.Clear();
        }

        private static Type FilaT =>
            typeof(EditorArancelesWindow).GetNestedType("FilaArancel", BindingFlags.NonPublic | BindingFlags.Public)!;

        private EditorArancelesWindow CrearVentanaConFilas(
            List<(string Codigo, decimal Precio, decimal PrecioBase)> filas)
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

            // Stub de MessageBox para no requerir STA (en headless el MessageBox real fallaria,
            // pero el handler blindado lo traga; aca lo stubbemos para aislar el guardado).
            typeof(EditorArancelesWindow)
                .GetProperty("MostrarMensaje", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(win, new Func<string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult>(
                    (_, _, _, _) => MessageBoxResult.OK));
            return win;
        }

        private static void Invocar(EditorArancelesWindow win, string metodo)
        {
            var m = typeof(EditorArancelesWindow)
                .GetMethod(metodo, BindingFlags.NonPublic | BindingFlags.Instance)!;
            // BtnGuardar_Click/BtnCerrar_Click reciben (sender, e); pasar nulls explicitos.
            var args = m.GetParameters().Length == 0 ? null : new object?[] { null, null };
            m.Invoke(win, args);
        }

        [Fact]
        public void BtnGuardar_en_exe_solo_lectura_guarda_en_perfil_y_no_lanza()
        {
            var win = CrearVentanaConFilas(new() { ("01.01", 999m, 100m) });

            // El guardado real contra el exe read-only NO debe lanzar (handler blindado).
            var ex = Record.Exception(() => Invocar(win, "BtnGuardar_Click"));
            ex.Should().BeNull("el handler blindado nunca debe propagar la excepcion al cierre de app");

            // El dato NO queda en el exe (solo-lectura)...
            File.ReadAllText(_exeJson).Should().Be("{}", "el exe es de solo-lectura, no se debe escribir ahi");
            // ...sino en el perfil del usuario, que siempre es escribible.
            File.Exists(_perfilJson).Should().BeTrue("fallback a %LocalAppData%/DentiPlan/aranceles.json");
            var leido = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, decimal>>(
                File.ReadAllText(_perfilJson));
            leido.Should().ContainKey("01.01").WhoseValue.Should().Be(999m,
                "el precio editado se persistio en el perfil a pesar del exe de solo-lectura");
        }
    }
}
